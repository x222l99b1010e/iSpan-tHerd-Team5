using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.CNT;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>黑名單生效期間不能購買，其他照常</summary>
	[Collection(DatabaseCollection.Name)]
	public class MemberBlockTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		// 開始日與結束日是離今天幾天，兩天都含在內
		[Theory]
		[InlineData(0, null, true)]
		[InlineData(-5, null, true)]
		[InlineData(0, 0, true)]
		[InlineData(-5, 3, true)]
		[InlineData(1, null, false)]
		[InlineData(-5, -1, false)]
		public async Task 只有生效期間不能下單(int start, int? end, bool blocked)
		{
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync();
			await BlockAsync(member, start, end);

			var problem = await ProblemAsync(async () => await _data.PlaceAsync(await _data.DraftAsync(member, items: (sku.SkuId, 1))));

			Assert.Equal(blocked ? MemberBlocks.CannotBuy : null, problem);
			Assert.Equal(blocked ? 0 : 1, await _data.OrderCountAsync(member));
			Assert.Equal(blocked ? 10 : 9, (await _data.StockOfAsync(sku.SkuId)).Total);
		}

		[Fact]
		public async Task 別人在黑名單裡不影響自己()
		{
			await BlockAsync(await _data.MemberAsync());
			var member = await _data.MemberAsync();
			var sku = await _data.StockedSkuAsync();

			Assert.Null(await ProblemAsync(async () => await _data.PlaceAsync(await _data.DraftAsync(member, items: (sku.SkuId, 1)))));
			Assert.Null(await CartMessageAsync(member));
		}

		[Fact]
		public async Task 打開購物車就看得到不能購買()
		{
			var member = await _data.MemberAsync();
			await BlockAsync(member);

			Assert.Equal(MemberBlocks.CannotBuy, await CartMessageAsync(member));
		}

		[Fact]
		public async Task 列入之前成立的訂單還是可以付款()
		{
			var member = await _data.MemberAsync();
			var order = await _data.OrderAsync(member, ((await _data.StockedSkuAsync()).SkuId, 1));
			await BlockAsync(member);

			await using var scope = database.NewScope();
			Assert.Contains(order.OrderNo, await scope.Get<IOrderPaymentService>().CreateFormAsync(order.OrderNo, member));
		}

		[Fact]
		public async Task 不能買新的付費文章但買過的照樣能看()
		{
			var member = await _data.MemberAsync();
			var (bought, another) = (await PaidArticleAsync(buyer: member), await PaidArticleAsync());
			await BlockAsync(member);

			await using var scope = database.NewScope();
			Assert.True((await scope.Get<ArticlePurchaseService>().StartAsync(bought, member)).IsPaid);
			Assert.True((await scope.Get<ArticleService>().FindAsync(bought, member))!.CanView);
			Assert.Equal(MemberBlocks.CannotBuy, await ProblemAsync(() => scope.Get<ArticlePurchaseService>().StartAsync(another, member)));
			Assert.False(await scope.Db.CntPurchases.AnyAsync(p => p.PageId == another));
		}

		[Fact]
		public async Task 後台列入後不能買取消後馬上可以()
		{
			var member = await _data.MemberAsync();

			await EditAsync(member, form => (form.IsBlacklisted, form.BlockReason) = (true, "測試原因"));
			Assert.Equal(MemberBlocks.CannotBuy, await CartMessageAsync(member));

			await EditAsync(member, form => form.IsBlacklisted = false);
			Assert.Null(await CartMessageAsync(member));
		}

		private async Task BlockAsync(int member, int start = 0, int? end = null)
		{
			await using var scope = database.NewScope();
			scope.Db.UserBlockHistories.Add(new UserBlockHistory
			{
				UserNumberId = member,
				Reason = "測試原因",
				Status = MemberBlocks.Active,
				StartDate = MemberBlocks.Today.AddDays(start),
				EndDate = end is { } days ? MemberBlocks.Today.AddDays(days) : null,
				Creator = TestData.StaffId
			});
			await scope.Db.SaveChangesAsync();
		}

		private static async Task<string?> ProblemAsync(Func<Task> work)
		{
			try
			{
				await work();
				return null;
			}
			catch (UserFacingException ex)
			{
				return ex.Message;
			}
		}

		private async Task<string?> CartMessageAsync(int member)
		{
			await using var scope = database.NewScope();
			return (await scope.Get<ICartService>().GetAsync(member, null, null)).BlockedMessage;
		}

		/// <summary>後台打開會員的表單，改完存檔</summary>
		private async Task EditAsync(int member, Action<MemberEditDto> change)
		{
			await using var scope = database.NewScope();
			scope.Get<SignedInUser>().UserNumberId = TestData.StaffId;
			var id = await scope.Db.AspNetUsers.Where(u => u.UserNumberId == member).Select(u => u.Id).SingleAsync();
			var form = (await scope.Get<IMemberAdminService>().GetFormAsync(id))!;
			change(form);
			await scope.Get<IMemberAdminService>().UpdateAsync(form);
		}

		/// <summary>已發布的付費文章；buyer 是已經買過的會員</summary>
		private async Task<int> PaidArticleAsync(int? buyer = null)
		{
			await using var scope = database.NewScope();
			var page = new CntPage
			{
				Title = "測試付費文章",
				Status = ArticleCodes.Published,
				IsPaidContent = true,
				Price = 200,
				CreatedDate = TaiwanTime.Now,
				PublishedDate = TaiwanTime.Now,
				PageType = new CntPageType { TypeName = $"測試分類{Guid.NewGuid():N}"[..20] }
			};
			if (buyer is { } member)
				page.CntPurchases.Add(new CntPurchase
				{
					UserNumberId = member,
					IsPaid = true,
					UnitPrice = 200,
					PaymentMethod = "LINEPAY",
					PaymentStatus = PurchaseStatus.Paid,
					Currency = "TWD",
					CreatedDate = TaiwanTime.Now
				});
			scope.Db.CntPages.Add(page);
			await scope.Db.SaveChangesAsync();
			return page.PageId;
		}
	}
}
