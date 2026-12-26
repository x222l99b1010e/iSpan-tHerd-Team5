using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.CNT;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.CNT
{
	/// <summary>後台設定文章的付費、價格與試閱字數，前台照著顯示</summary>
	[Collection(DatabaseCollection.Name)]
	public class PaidArticleTests(TestDatabase database)
	{
		private static readonly string LongText = new('字', 1000);

		private readonly TestData _data = new(database);

		[Fact]
		public async Task 免費改成付費之後沒買的人只看得到試閱()
		{
			var page = await _data.PaidArticleAsync(text: LongText, change: p => (p.IsPaidContent, p.Price) = (false, 0));
			Assert.True((await ReadAsync(page)).CanView);

			await EditAsync(page, form => (form.IsPaid, form.Price, form.PreviewLength) = (true, 150, 30));

			var article = await ReadAsync(page);
			Assert.True(article.IsPaidContent);
			Assert.False(article.CanView);
			Assert.Equal(150, article.Price);
			Assert.Equal(LongText[..30] + "…", article.Preview);
			Assert.Empty(article.Blocks);
		}

		[Fact]
		public async Task 付費一定要填價格()
		{
			var page = await _data.PaidArticleAsync(change: p => (p.IsPaidContent, p.Price) = (false, 0));
			Assert.Null((await FormAsync(page)).Price);

			var errors = await EditAsync(page, form => form.IsPaid = true);

			Assert.Equal(nameof(ArticleEditDto.Price), Assert.Single(errors).Field);
			Assert.True((await ReadAsync(page)).CanView);
		}

		[Theory]
		[InlineData(0, 200, false)]
		[InlineData(1, 0, true)]
		[InlineData(100_000, 1000, true)]
		[InlineData(100_001, 200, false)]
		[InlineData(100, -1, false)]
		[InlineData(100, 1001, false)]
		public void 價格與試閱字數有範圍(int price, int previewLength, bool isValid)
		{
			var form = new ArticleEditDto { Title = "標題", PageTypeId = 1, IsPaid = true, Price = price, PreviewLength = previewLength };

			Assert.Equal(isValid, Validator.TryValidateObject(form, new ValidationContext(form), null, validateAllProperties: true));
		}

		// 全文 1000 字、300 字與 1 字
		[Theory]
		[InlineData(1000, null, 200)]
		[InlineData(1000, 0, 0)]
		[InlineData(1000, 500, 500)]
		[InlineData(1000, 1000, 500)]
		[InlineData(300, null, 150)]
		[InlineData(1, null, 0)]
		public async Task 試閱最多到全文的一半(int length, int? setting, int shown)
		{
			var page = await _data.PaidArticleAsync(text: LongText[..length], change: p => p.PreviewLength = setting);

			Assert.Equal(shown == 0 ? "" : LongText[..shown] + "…", (await ReadAsync(page)).Preview);
		}

		[Fact]
		public async Task 改價格不影響已經買過的人()
		{
			var member = await _data.MemberAsync();
			var page = await _data.PaidArticleAsync(buyer: member);

			await EditAsync(page, form => form.Price = 500);

			Assert.True((await ReadAsync(page, member)).CanView);
			Assert.Equal(500, (await ReadAsync(page)).Price);
			await using var scope = database.NewScope();
			Assert.Equal(200, await scope.Db.CntPurchases.Where(p => p.PageId == page).Select(p => p.UnitPrice).SingleAsync());
		}

		[Fact]
		public async Task 改成免費後都看得到改回付費時價格還在()
		{
			var member = await _data.MemberAsync();
			var page = await _data.PaidArticleAsync(buyer: member, change: p => p.PreviewLength = 50);

			// 選免費時畫面不會送出價格與試閱字數
			await EditAsync(page, form => (form.IsPaid, form.Price, form.PreviewLength) = (false, null, null));
			Assert.True((await ReadAsync(page)).CanView);

			var form = await FormAsync(page);
			Assert.Equal((false, 200, 50, 1), (form.IsPaid, form.Price, form.PreviewLength, form.Buyers));

			await EditAsync(page, form => form.IsPaid = true);
			Assert.False((await ReadAsync(page)).CanView);
			Assert.True((await ReadAsync(page, member)).CanView);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public async Task 下架後只有買過的人可以繼續看(bool isPaidContent)
		{
			var (member, other) = (await _data.MemberAsync(), await _data.MemberAsync());
			var page = await _data.PaidArticleAsync(buyer: member, change: p =>
			{
				p.IsPaidContent = isPaidContent;
				p.CntPurchases.Add(new CntPurchase { UserNumberId = other, IsPaid = false, UnitPrice = 200, PaymentMethod = "LINEPAY", PaymentStatus = PurchaseStatus.Pending, Currency = "TWD", CreatedDate = p.CreatedDate });
			});
			Assert.False((await ReadAsync(page, member)).IsArchived);

			var form = await FormAsync(page);
			form.Status = ArticleCodes.Archived;
			await using (var scope = database.NewScope())
				Assert.Equal("已儲存，前台不再顯示這篇文章，買過的 1 位會員可以繼續看", (await scope.Get<IArticleAdminService>().SaveAsync(form)).Message);

			var article = await ReadAsync(page, member);
			Assert.True(article.IsArchived);
			Assert.True(article.CanView);
			Assert.NotEmpty(article.Blocks);
			var purchased = await PurchasedAsync(member);
			Assert.Equal((true, true), (purchased.IsAvailable, purchased.IsArchived));

			Assert.Null(await FindAsync(page, other));
			Assert.Null(await FindAsync(page, null));
			await using var last = database.NewScope();
			var title = await last.Db.CntPages.Where(p => p.PageId == page).Select(p => p.Title).SingleAsync();
			Assert.Empty((await last.Get<ArticleService>().SearchAsync(null, title, 1, 12)).Items);
		}

		[Fact]
		public async Task 改成草稿或移到回收桶後買過的人也看不到()
		{
			var member = await _data.MemberAsync();
			var page = await _data.PaidArticleAsync(buyer: member);

			await EditAsync(page, form => form.Status = ArticleCodes.Draft);
			Assert.Null(await FindAsync(page, member));
			Assert.False((await PurchasedAsync(member)).IsAvailable);

			await EditAsync(page, form => form.Status = ArticleCodes.Archived);
			Assert.True((await ReadAsync(page, member)).CanView);

			await using (var scope = database.NewScope()) await scope.Get<IArticleAdminService>().TrashAsync(page);
			Assert.Null(await FindAsync(page, member));
			Assert.False((await PurchasedAsync(member)).IsAvailable);
		}

		[Fact]
		public async Task 別人剛改過付費設定時不會蓋掉()
		{
			var page = await _data.PaidArticleAsync();
			var opened = await FormAsync(page);

			await EditAsync(page, form => form.Price = 300);
			opened.Title = "改過的標題";

			await using var scope = database.NewScope();
			var error = await Assert.ThrowsAsync<UserFacingException>(() => scope.Get<IArticleAdminService>().SaveAsync(opened));
			Assert.Equal(UserFacingException.ChangedByOthers, error.Message);
			Assert.Equal(300, (await ReadAsync(page)).Price);
		}

		private async Task<ArticleFormDto> FormAsync(int page)
		{
			await using var scope = database.NewScope();
			return (await scope.Get<IArticleAdminService>().GetFormAsync(page))!;
		}

		/// <summary>後台打開編輯頁，改完存檔</summary>
		private async Task<List<FieldError>> EditAsync(int page, Action<ArticleEditDto> change)
		{
			var form = await FormAsync(page);
			change(form);
			await using var scope = database.NewScope();
			return (await scope.Get<IArticleAdminService>().SaveAsync(form)).Errors;
		}

		private async Task<ArticleViewDto> ReadAsync(int page, int? member = null) => (await FindAsync(page, member))!;

		private async Task<ArticleViewDto?> FindAsync(int page, int? member)
		{
			await using var scope = database.NewScope();
			return await scope.Get<ArticleService>().FindAsync(page, member);
		}

		/// <summary>「我買過的文章」裡唯一的一篇</summary>
		private async Task<PurchasedArticleDto> PurchasedAsync(int member)
		{
			await using var scope = database.NewScope();
			return Assert.Single((await scope.Get<ArticlePurchaseService>().GetPurchasedAsync(member, 1, 12)).Items);
		}
	}
}
