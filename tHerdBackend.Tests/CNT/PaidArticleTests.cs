using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Interfaces.CS;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.CNT;
using tHerdBackend.Services.CNT.Payments;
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

		[Theory]
		[InlineData(0, 0)]
		[InlineData(30, 30)]
		[InlineData(500, 80)]
		[InlineData(null, 80)]
		public async Task 清單的開頭不會比試閱多(int? setting, int shown)
		{
			var page = await _data.PaidArticleAsync(text: LongText, change: p => p.PreviewLength = setting);

			Assert.Equal(shown == 0 ? "" : LongText[..shown] + "…", (await CardAsync(page)).Excerpt);
		}

		[Fact]
		public async Task 短文章在清單也只露出一半()
		{
			var page = await _data.PaidArticleAsync(text: LongText[..60]);

			Assert.Equal(LongText[..30] + "…", (await CardAsync(page)).Excerpt);
		}

		[Fact]
		public async Task 購買日期是付款成功的時間()
		{
			var member = await _data.MemberAsync();
			var paid = new DateTime(2026, 12, 20, 9, 0, 0);
			await _data.PaidArticleAsync(buyer: member, change: p =>
			{
				var purchase = p.CntPurchases.Single();
				(purchase.CreatedDate, purchase.RevisedDate) = (paid.AddDays(-19), paid);
			});

			Assert.Equal(paid, (await PurchasedAsync(member)).PurchasedDate);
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

		[Fact]
		public async Task 付款途中文章被下架改成草稿就不扣款()
		{
			var (page, purchase) = await PayingAsync("9001");
			await EditAsync(page, form => form.Status = ArticleCodes.Draft);
			var calls = new List<string>();

			var outcome = await ConfirmAsync(purchase, "9001", path =>
			{
				calls.Add(path);
				return Task.CompletedTask;
			});

			Assert.Equal(PurchaseOutcome.Withdrawn, outcome);
			Assert.Empty(calls);
		}

		[Fact]
		public async Task 兩個分頁各扣一次時多扣的會退款()
		{
			var (page, purchase) = await PayingAsync("9002");
			var calls = new List<string>();

			var outcome = await ConfirmAsync(purchase, "9002", async path =>
			{
				calls.Add(path);
				if (!path.EndsWith("/confirm", StringComparison.Ordinal)) return;
				// 等 LINE Pay 回答的時候，另一個分頁換了新的交易而且先付好了
				await using var other = database.NewScope();
				await other.Db.CntPurchases.Where(p => p.PurchaseId == purchase).ExecuteUpdateAsync(set => set
					.SetProperty(p => p.GatewayTransactionId, "9003").SetProperty(p => p.IsPaid, true).SetProperty(p => p.PaymentStatus, PurchaseStatus.Paid));
			});

			Assert.Equal(PurchaseOutcome.Paid, outcome);
			Assert.Equal(["/v3/payments/9002/confirm", "/v3/payments/9002/refund"], calls);
			await using var scope = database.NewScope();
			var saved = await scope.Db.CntPurchases.Where(p => p.PageId == page).OrderBy(p => p.PurchaseId)
				.Select(p => new ValueTuple<string, string, bool>(p.GatewayTransactionId!, p.PaymentStatus, p.IsPaid)).ToListAsync();
			Assert.Equal([("9003", PurchaseStatus.Paid, true), ("9002", PurchaseStatus.Refunded, false)], saved);

			// 很快退成功的沒有工單，改用信通知
			var email = await scope.Db.CntPurchases.Where(p => p.PurchaseId == purchase)
				.Join(scope.Db.AspNetUsers, p => p.UserNumberId, u => u.UserNumberId, (_, u) => u.Email).SingleAsync();
			Assert.Equal("重複付款的款項已經退回", Assert.Single(scope.Get<SentMails>().To(email!)).Subject);
		}

		[Fact]
		public async Task 重複付款一直退不掉時開一張工單()
		{
			var (_, waiting) = await PayingAsync("9004");
			var (_, stuck) = await PayingAsync("9005");
			await using (var scope = database.NewScope())
			{
				await scope.Db.CntPurchases.Where(p => p.PurchaseId == waiting || p.PurchaseId == stuck).ExecuteUpdateAsync(set => set
					.SetProperty(p => p.PaymentStatus, PurchaseStatus.RefundPending)
					.SetProperty(p => p.RevisedDate, p => p.PurchaseId == stuck ? TaiwanTime.Now.AddHours(-2) : TaiwanTime.Now.AddMinutes(-10)));
			}

			for (var i = 0; i < 2; i++) await SettleAsync("""{"returnCode":"9000"}""");

			Assert.Equal(0, await TicketsAsync(waiting));
			Assert.Equal(1, await TicketsAsync(stuck));

			// 工單上只有開單時系統寫的那一則，不算回覆過，也沒有信可以重寄
			var ticket = await TicketOfAsync(stuck);
			await using (var scope = database.NewScope())
			{
				var tickets = scope.Get<ICsTicketAdminService>();
				Assert.False((await tickets.GetDetailsAsync(ticket))!.HasReply);
				await Assert.ThrowsAsync<UserFacingException>(() => tickets.ResendAsync(ticket, TestData.StaffId));
			}

			await SettleAsync("""{"returnCode":"0000","info":{}}""");
			await using var last = database.NewScope();
			Assert.Equal(PurchaseStatus.Refunded, await last.Db.CntPurchases.Where(p => p.PurchaseId == stuck).Select(p => p.PaymentStatus).SingleAsync());
			var details = (await last.Get<ICsTicketAdminService>().GetDetailsAsync(ticket))!;
			Assert.True(details.HasReply);
			Assert.Equal(TicketCodes.StatusReplied, details.Status);
			Assert.Contains("多收的款項已經退回", System.Net.WebUtility.HtmlDecode(details.Messages[^1].Text));
			// 工單上告訴過了，不另外寄信
			var email = await last.Db.CsTickets.Where(t => t.TicketId == ticket).Select(t => t.Email).SingleAsync();
			Assert.DoesNotContain(last.Get<SentMails>().To(email!), m => m.Subject == "重複付款的款項已經退回");
		}

		/// <summary>LINE Pay 都這樣回答時，執行一次背景確認</summary>
		private async Task SettleAsync(string answer)
		{
			await using var scope = database.NewScope();
			await PurchasesWith(scope, _ => Task.FromResult<string?>(answer)).SettlePendingAsync();
		}

		private async Task<int> TicketsAsync(int purchase)
		{
			await using var scope = database.NewScope();
			return await scope.Db.CsTickets.CountAsync(t => t.Subject.Contains($"文章購買 {purchase} "));
		}

		private async Task<int> TicketOfAsync(int purchase)
		{
			await using var scope = database.NewScope();
			return await scope.Db.CsTickets.Where(t => t.Subject.Contains($"文章購買 {purchase} ")).Select(t => t.TicketId).SingleAsync();
		}

		/// <summary>一篇付費文章，和一筆正在 LINE Pay 付款的購買</summary>
		private async Task<(int Page, int Purchase)> PayingAsync(string transactionId)
		{
			var member = await _data.MemberAsync();
			var page = await _data.PaidArticleAsync();
			await using var scope = database.NewScope();
			var purchase = new CntPurchase
			{
				UserNumberId = member, PageId = page, UnitPrice = 200, PaymentMethod = "LINEPAY", PaymentStatus = PurchaseStatus.Pending,
				GatewayTransactionId = transactionId, Currency = "TWD", CreatedDate = DateTime.Now
			};
			scope.Db.CntPurchases.Add(purchase);
			await scope.Db.SaveChangesAsync();
			return (page, purchase.PurchaseId);
		}

		/// <summary>用假的 LINE Pay 完成付款，每次呼叫都回答成功</summary>
		private async Task<PurchaseOutcome> ConfirmAsync(int purchase, string transactionId, Func<string, Task> onCall)
		{
			await using var scope = database.NewScope();
			var service = PurchasesWith(scope, async request =>
			{
				await onCall(request.RequestUri!.AbsolutePath);
				return """{"returnCode":"0000","info":{}}""";
			});
			return (await service.ConfirmAsync(purchase, transactionId)).Outcome;
		}

		/// <summary>用假的 LINE Pay 的購買服務</summary>
		private static ArticlePurchaseService PurchasesWith(TestScope scope, Func<HttpRequestMessage, Task<string?>> answer)
		{
			var options = Options.Create(new LinePayOptions { BaseUrl = "https://linepay.test", ChannelId = "test", ChannelSecret = "test", ConfirmUrl = "https://x.test", CancelUrl = "https://x.test" });
			return new ArticlePurchaseService(scope.Db, new LinePayClient(new HttpClient(new FakeHttp(answer)), options), scope.Get<IEmailSender>(), NullLogger<ArticlePurchaseService>.Instance);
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

		/// <summary>文章清單上的卡片</summary>
		private async Task<ArticleCardDto> CardAsync(int page)
		{
			await using var scope = database.NewScope();
			var title = await scope.Db.CntPages.Where(p => p.PageId == page).Select(p => p.Title).SingleAsync();
			return (await scope.Get<ArticleService>().SearchAsync(null, title, 1, 12)).Items.Single(card => card.PageId == page);
		}

		/// <summary>「我買過的文章」裡唯一的一篇</summary>
		private async Task<PurchasedArticleDto> PurchasedAsync(int member)
		{
			await using var scope = database.NewScope();
			return Assert.Single((await scope.Get<ArticlePurchaseService>().GetPurchasedAsync(member, 1, 12)).Items);
		}
	}
}
