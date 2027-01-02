using System.Net;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.CNT.Payments;
using tHerdBackend.Services.CS;

namespace tHerdBackend.Services.CNT
{
	/// <summary>
	/// 會員用 LINE Pay 買付費文章。
	/// 同一位會員、同一篇文章只留一筆還沒付款的紀錄，重新付款時換成新的交易，舊的付款頁就不會再扣款。
	/// 有沒有付款只看 LINE Pay 的回答；查不到結果時先不下結論，由 <see cref="ArticlePaymentWorker"/> 稍後再確認
	/// </summary>
	public class ArticlePurchaseService
	{
		private const string LinePay = "LINEPAY";
		private const int MaxPageSize = 48;

		// 太新的可能會員還在付款，太舊的 LINE Pay 已經作廢
		private static readonly TimeSpan SettleAfter = TimeSpan.FromMinutes(2);
		private static readonly TimeSpan SettleUntil = TimeSpan.FromDays(1);
		private const int SettleBatch = 50;

		// 自動退款試了這麼久還沒成功，就請客服處理
		private static readonly TimeSpan RefundTicketAfter = TimeSpan.FromHours(1);

		private readonly tHerdDBContext _db;
		private readonly LinePayClient _linePay;
		private readonly IEmailSender _email;
		private readonly ILogger<ArticlePurchaseService> _logger;

		public ArticlePurchaseService(tHerdDBContext db, LinePayClient linePay, IEmailSender email, ILogger<ArticlePurchaseService> logger)
		{
			_db = db;
			_linePay = linePay;
			_email = email;
			_logger = logger;
		}

		/// <summary>開始購買，回傳 LINE Pay 的付款網址；上次的付款其實已經成功時，直接當成買過了</summary>
		public async Task<StartPurchaseResult> StartAsync(int pageId, int userNumberId, CancellationToken ct = default)
		{
			var article = await _db.CntPages.AsNoTracking()
				.Where(p => p.PageId == pageId && !p.IsDeleted && p.Status == ArticleCodes.Published)
				.Select(p => new { p.Title, p.IsPaidContent, p.Price })
				.FirstOrDefaultAsync(ct) ?? throw new UserFacingException("找不到這篇文章，可能已經下架");
			if (!article.IsPaidContent) throw new UserFacingException("這篇文章是免費的，不用購買");
			if (article.Price is not > 0 || article.Price != decimal.Truncate(article.Price.Value))
				throw new UserFacingException("這篇文章還沒有設定售價，暫時不能購買");

			if (await HasBoughtAsync(userNumberId, pageId, 0, ct)) return new() { IsPaid = true };
			// 列入黑名單之前已經在付款的，由 ArticlePaymentWorker 確認結果，不會扣了錢卻沒有記錄
			await _db.EnsureCanBuyAsync(userNumberId, ct);

			var pending = await FindOrAddPendingAsync(pageId, userNumberId, article.Price.Value, ct);
			try
			{
				if (pending.GatewayTransactionId != null && pending.PaymentStatus == PurchaseStatus.Pending && LastChanged(pending) > TaiwanTime.Now - SettleUntil)
				{
					var last = await SettleAsync(pending, approved: false, CancellationToken.None);
					if (last == PurchaseOutcome.Paid) return new() { IsPaid = true };
					if (last == PurchaseOutcome.Withdrawn) throw new UserFacingException("這篇文章剛剛停止販售或改成免費了，沒有扣款，請重新整理");
					// 上一次可能已經扣款，這時再開新的付款會重複扣
					if (last == PurchaseOutcome.Pending) throw new UserFacingException("上一次的付款還在確認，請過幾分鐘再試");
				}

				var payment = await _linePay.RequestAsync(pending.PurchaseId, article.Title, article.Price.Value, ct);
				var saved = await _db.CntPurchases.Where(p => p.PurchaseId == pending.PurchaseId && !p.IsPaid)
					.ExecuteUpdateAsync(set => set
						.SetProperty(p => p.UnitPrice, article.Price.Value)
						.SetProperty(p => p.PaymentStatus, PurchaseStatus.Pending)
						.SetProperty(p => p.GatewayTransactionId, payment.TransactionId)
						.SetProperty(p => p.RevisedDate, TaiwanTime.Now), ct);
				return saved == 0 ? new() { IsPaid = true } : new() { PaymentUrl = payment.PaymentUrl };
			}
			catch (LinePayException ex)
			{
				_logger.LogError(ex, "建立文章付款失敗：PurchaseId={PurchaseId}", pending.PurchaseId);
				throw new UserFacingException("LINE Pay 暫時無法使用，沒有扣款，請稍後再試");
			}
		}

		/// <summary>
		/// 會員在 LINE Pay 同意付款後回到網站。這個網址誰都能打開，所以交易編號要和紀錄的一樣，
		/// 金額用紀錄裡的，並且由 LINE Pay 回答成功才算付款
		/// </summary>
		public async Task<(PurchaseOutcome Outcome, int? PageId)> ConfirmAsync(int purchaseId, string? transactionId, CancellationToken ct = default)
		{
			var purchase = await _db.CntPurchases.AsNoTracking().FirstOrDefaultAsync(p => p.PurchaseId == purchaseId, ct);
			if (purchase == null) return (PurchaseOutcome.Failed, null);
			if (purchase.IsPaid) return (PurchaseOutcome.Paid, purchase.PageId);
			if (string.IsNullOrEmpty(purchase.GatewayTransactionId) || purchase.GatewayTransactionId != transactionId?.Trim()
				|| purchase.PaymentStatus != PurchaseStatus.Pending)
			{
				_logger.LogWarning("LINE Pay 導回來的交易和紀錄不符，沒有確認付款：PurchaseId={PurchaseId}", purchaseId);
				return (PurchaseOutcome.Failed, purchase.PageId);
			}
			// 會員關掉分頁也要把付款做完，不能停在扣款之後、記錄之前
			return (await SettleAsync(purchase, approved: true, CancellationToken.None), purchase.PageId);
		}

		/// <summary>這筆購買是哪一篇文章；找不到是 null</summary>
		public Task<int?> FindPageIdAsync(int purchaseId, CancellationToken ct = default)
			=> _db.CntPurchases.Where(p => p.PurchaseId == purchaseId).Select(p => (int?)p.PageId).FirstOrDefaultAsync(ct);

		public async Task<PagedResult<PurchasedArticleDto>> GetPurchasedAsync(int userNumberId, int page, int pageSize, CancellationToken ct = default)
		{
			pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
			var purchases = _db.CntPurchases.AsNoTracking().Where(p => p.UserNumberId == userNumberId && p.IsPaid);
			var total = await purchases.CountAsync(ct);
			page = Paging.Clamp(page, total, pageSize);
			var items = await purchases
				.OrderByDescending(p => p.RevisedDate ?? p.CreatedDate).ThenByDescending(p => p.PurchaseId)
				.Skip((page - 1) * pageSize).Take(pageSize)
				.Select(p => new PurchasedArticleDto
				{
					PurchaseId = p.PurchaseId,
					PageId = p.PageId,
					Title = p.Page.Title,
					CategoryName = p.Page.PageType.TypeName,
					UnitPrice = p.UnitPrice,
					// 付款成功時會更新修改時間，之後不再變動；建立時間是第一次按購買，可能早很多天
					PurchasedDate = p.RevisedDate ?? p.CreatedDate,
					IsAvailable = !p.Page.IsDeleted && (p.Page.Status == ArticleCodes.Published || p.Page.Status == ArticleCodes.Archived),
					IsArchived = p.Page.Status == ArticleCodes.Archived
				}).ToListAsync(ct);
			return new(items, total, page, pageSize);
		}

		/// <summary>把還沒有結果的付款、還沒退成功的退款再處理一次，回傳有結果的筆數</summary>
		public async Task<int> SettlePendingAsync(CancellationToken ct = default)
		{
			if (!_linePay.IsConfigured) return 0;

			var now = TaiwanTime.Now;
			var (from, to) = (now - SettleUntil, now - SettleAfter);
			var purchases = await _db.CntPurchases.AsNoTracking()
				.Where(p => !p.IsPaid && p.PaymentMethod == LinePay && p.GatewayTransactionId != null)
				.Where(p => p.PaymentStatus == PurchaseStatus.RefundPending
					|| (p.PaymentStatus == PurchaseStatus.Pending && (p.RevisedDate ?? p.CreatedDate) > from && (p.RevisedDate ?? p.CreatedDate) < to))
				.OrderBy(p => p.PurchaseId).Take(SettleBatch)
				.ToListAsync(ct);

			var settled = 0;
			foreach (var purchase in purchases)
			{
				ct.ThrowIfCancellationRequested();
				if (purchase.PaymentStatus == PurchaseStatus.RefundPending)
				{
					if (await RefundAsync(purchase)) settled++;
					else if (LastChanged(purchase) < now - RefundTicketAfter) await OpenRefundTicketAsync(purchase, ct);
				}
				else if (await SettleAsync(purchase, approved: false, CancellationToken.None) is not (PurchaseOutcome.Pending or PurchaseOutcome.Waiting)) settled++;
			}
			return settled;
		}

		// 同時按兩次購買時，鎖住文章那一列讓第二個請求排隊，就不會多出一筆
		private Task<CntPurchase> FindOrAddPendingAsync(int pageId, int userNumberId, decimal price, CancellationToken ct)
			=> _db.InTransactionAsync(async () =>
			{
				await _db.Database.ExecuteSqlAsync($"SELECT 1 FROM CNT_Page WITH (UPDLOCK) WHERE PageId = {pageId}", ct);
				var purchase = await _db.CntPurchases.AsNoTracking()
					.Where(p => p.UserNumberId == userNumberId && p.PageId == pageId && !p.IsPaid && p.PaymentMethod == LinePay
						&& p.PaymentStatus != PurchaseStatus.RefundPending && p.PaymentStatus != PurchaseStatus.Refunded)
					.OrderByDescending(p => p.PurchaseId)
					.FirstOrDefaultAsync(ct);
				if (purchase != null) return purchase;

				purchase = new CntPurchase
				{
					UserNumberId = userNumberId,
					PageId = pageId,
					UnitPrice = price,
					PaymentMethod = LinePay,
					PaymentStatus = PurchaseStatus.Pending,
					Currency = "TWD",
					CreatedDate = TaiwanTime.Now
				};
				_db.CntPurchases.Add(purchase);
				await _db.SaveChangesAsync(ct);
				_db.Entry(purchase).State = EntityState.Detached;
				return purchase;
			}, ct);

		private static DateTime LastChanged(CntPurchase purchase) => purchase.RevisedDate ?? purchase.CreatedDate;

		private Task<bool> HasBoughtAsync(int userNumberId, int pageId, int exceptPurchaseId, CancellationToken ct)
			=> _db.CntPurchases.AnyAsync(p => p.UserNumberId == userNumberId && p.PageId == pageId && p.IsPaid && p.PurchaseId != exceptPurchaseId, ct);

		/// <summary>問清楚一筆還沒有結果的付款並記下來</summary>
		/// <param name="approved">會員剛從 LINE Pay 同意付款回來，不用先查狀態</param>
		private async Task<PurchaseOutcome> SettleAsync(CntPurchase purchase, bool approved, CancellationToken ct)
		{
			var transactionId = purchase.GatewayTransactionId!;
			try
			{
				var state = approved ? LinePayState.Approved : await _linePay.CheckAsync(transactionId, ct);
				var bought = await HasBoughtAsync(purchase.UserNumberId, purchase.PageId, purchase.PurchaseId, ct);
				if (state == LinePayState.Approved && !bought)
				{
					// 付款途中改回草稿、移到回收桶或改成免費，不確認就不會扣款
					if (!await IsStillForSaleAsync(purchase.PageId, ct))
					{
						await SetStatusAsync(purchase.PurchaseId, transactionId, PurchaseStatus.Cancelled);
						return PurchaseOutcome.Withdrawn;
					}
					state = await ChargeAsync(purchase, transactionId, ct);
				}

				switch (state)
				{
					case LinePayState.Paid:
						return await RecordPaidAsync(purchase, transactionId);
					case LinePayState.Approved when bought:
						// 不確認就不會扣款
						await SetStatusAsync(purchase.PurchaseId, transactionId, PurchaseStatus.Cancelled);
						return PurchaseOutcome.Paid;
					case LinePayState.Cancelled:
						await SetStatusAsync(purchase.PurchaseId, transactionId, PurchaseStatus.Cancelled);
						return PurchaseOutcome.Cancelled;
					case LinePayState.Failed:
						await SetStatusAsync(purchase.PurchaseId, transactionId, PurchaseStatus.Failed);
						return PurchaseOutcome.Failed;
					case LinePayState.Waiting:
						return PurchaseOutcome.Waiting;
					default:
						return PurchaseOutcome.Pending;
				}
			}
			catch (LinePayException ex)
			{
				_logger.LogWarning(ex, "還不知道文章付款的結果，稍後再確認：PurchaseId={PurchaseId}", purchase.PurchaseId);
				return PurchaseOutcome.Pending;
			}
		}

		// 下架的文章買過的人還看得到，所以已經同意付款的照常完成
		private Task<bool> IsStillForSaleAsync(int pageId, CancellationToken ct)
			=> _db.CntPages.AnyAsync(p => p.PageId == pageId && !p.IsDeleted && p.IsPaidContent
				&& (p.Status == ArticleCodes.Published || p.Status == ArticleCodes.Archived), ct);

		// 確認付款沒有得到成功的回答時，錢可能已經扣了（逾時、重複送出），所以再查一次狀態才下結論
		private async Task<LinePayState> ChargeAsync(CntPurchase purchase, string transactionId, CancellationToken ct)
		{
			try
			{
				await _linePay.ConfirmAsync(transactionId, purchase.UnitPrice, ct);
				return LinePayState.Paid;
			}
			catch (LinePayException ex)
			{
				_logger.LogWarning(ex, "確認文章付款沒有成功，改查付款狀態：PurchaseId={PurchaseId}", purchase.PurchaseId);
				return await _linePay.CheckAsync(transactionId, ct);
			}
		}

		// 錢已經扣了，記錄一定要寫完，所以不看請求有沒有中斷
		private async Task<PurchaseOutcome> RecordPaidAsync(CntPurchase purchase, string transactionId)
		{
			try
			{
				var recorded = await _db.CntPurchases.Where(p => p.PurchaseId == purchase.PurchaseId && !p.IsPaid)
					.ExecuteUpdateAsync(set => set
						.SetProperty(p => p.IsPaid, true)
						.SetProperty(p => p.PaymentStatus, PurchaseStatus.Paid)
						.SetProperty(p => p.GatewayTransactionId, transactionId)
						.SetProperty(p => p.RevisedDate, TaiwanTime.Now), CancellationToken.None);
				if (recorded == 0) await RefundIfChargedTwiceAsync(purchase, transactionId);
			}
			catch (Exception ex) when (SqlErrors.IsDuplicate(ex))
			{
				_logger.LogError("會員重複付款買同一篇文章，進行退款：PurchaseId={PurchaseId}", purchase.PurchaseId);
				await SetStatusAsync(purchase.PurchaseId, transactionId, PurchaseStatus.RefundPending);
				await RefundAsync(purchase);
			}
			return PurchaseOutcome.Paid;
		}

		/// <summary>
		/// 這筆購買已經記成付過款。記的是同一筆交易就沒事；是另一筆的話，代表兩個分頁各扣了一次，
		/// 多扣的另外記一筆等退款，才不會漏掉
		/// </summary>
		private async Task RefundIfChargedTwiceAsync(CntPurchase purchase, string transactionId)
		{
			if (await _db.CntPurchases.AnyAsync(p => p.GatewayTransactionId == transactionId
				&& (p.IsPaid || p.PaymentStatus == PurchaseStatus.RefundPending || p.PaymentStatus == PurchaseStatus.Refunded), CancellationToken.None)) return;

			_logger.LogError("同一筆文章購買扣了兩次款，進行退款：PurchaseId={PurchaseId}", purchase.PurchaseId);
			var extra = new CntPurchase
			{
				UserNumberId = purchase.UserNumberId,
				PageId = purchase.PageId,
				UnitPrice = purchase.UnitPrice,
				PaymentMethod = LinePay,
				PaymentStatus = PurchaseStatus.RefundPending,
				GatewayTransactionId = transactionId,
				Currency = purchase.Currency,
				CreatedDate = TaiwanTime.Now
			};
			_db.CntPurchases.Add(extra);
			await _db.SaveChangesAsync(CancellationToken.None);
			_db.Entry(extra).State = EntityState.Detached;
			await RefundAsync(extra);
		}

		private async Task<bool> RefundAsync(CntPurchase purchase)
		{
			try
			{
				await _linePay.RefundAsync(purchase.GatewayTransactionId!, CancellationToken.None);
				var toldInTicket = await _db.InTransactionAsync(async () =>
				{
					await SetStatusAsync(purchase.PurchaseId, purchase.GatewayTransactionId!, PurchaseStatus.Refunded);
					// 之前退不成功時開過工單的話，在上面告訴客戶
					var reported = await _db.ReportRefundedAsync(purchase.UserNumberId, RefundSubject(purchase.PurchaseId), CancellationToken.None);
					await _db.SaveChangesAsync(CancellationToken.None);
					return reported;
				}, CancellationToken.None);
				// 很快就退成功的沒有工單，寄信告訴會員
				if (!toldInTicket) await MailRefundedAsync(purchase);
				return true;
			}
			catch (LinePayException ex)
			{
				_logger.LogError(ex, "重複付款的退款還沒成功，稍後再試：PurchaseId={PurchaseId}", purchase.PurchaseId);
				return false;
			}
		}

		/// <summary>錢已經退了，這封信寄不出去只記下來，不能讓付款流程變成失敗。不等寄完，寄信最久要半分鐘</summary>
		private async Task MailRefundedAsync(CntPurchase purchase)
		{
			try
			{
				var email = await _db.AspNetUsers.Where(u => u.UserNumberId == purchase.UserNumberId).Select(u => u.Email).FirstOrDefaultAsync();
				if (string.IsNullOrEmpty(email) || UserProfileRules.IsDeletedEmail(email)) return;

				var title = await _db.CntPages.Where(p => p.PageId == purchase.PageId).Select(p => p.Title).FirstOrDefaultAsync();
				var body = $"<p>您好：</p><p>您購買的文章「{WebUtility.HtmlEncode(title)}」重複付了一次款，多收的 {purchase.UnitPrice.ToMoney()} 已經退回，不需要再做任何事。</p>"
					+ "<p>有問題請到網站的客服表單留言。</p>";
				_ = DeliverAsync(email, "重複付款的款項已經退回", body, purchase.PurchaseId);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "沒有寄出退款通知：PurchaseId={PurchaseId}", purchase.PurchaseId);
			}
		}

		private async Task DeliverAsync(string email, string subject, string body, int purchaseId)
		{
			try
			{
				await _email.SendEmailAsync(email, subject, body);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "退款通知寄送失敗：PurchaseId={PurchaseId}", purchaseId);
			}
		}

		private static string RefundSubject(int purchaseId) => $"待退款：文章購買 {purchaseId} 重複付款，自動退款沒有成功";

		/// <summary>一筆退款只開一張工單，之後仍會繼續試著自動退款</summary>
		private async Task OpenRefundTicketAsync(CntPurchase purchase, CancellationToken ct)
		{
			var subject = RefundSubject(purchase.PurchaseId);
			if (await _db.CsTickets.AnyAsync(t => t.UserId == purchase.UserNumberId && t.Subject == subject, ct)) return;

			var title = await _db.CntPages.Where(p => p.PageId == purchase.PageId).Select(p => p.Title).FirstOrDefaultAsync(ct);
			await _db.AddRefundTicketAsync(purchase.UserNumberId, subject,
				$"系統會繼續試著自動退款。請先到 LINE Pay 後台確認交易 {purchase.GatewayTransactionId} 還沒有退款，再人工處理",
				$"您購買的文章「{title}」重複付了一次款，多收了 {purchase.UnitPrice.ToMoney()}。", ct);
			await _db.SaveChangesAsync(ct);
		}

		// 會員可能已經重新開始付款，換成別的交易，這時不能改到新的那一筆
		private Task SetStatusAsync(int purchaseId, string transactionId, string status)
			=> _db.CntPurchases.Where(p => p.PurchaseId == purchaseId && p.GatewayTransactionId == transactionId && !p.IsPaid)
				.ExecuteUpdateAsync(set => set.SetProperty(p => p.PaymentStatus, status).SetProperty(p => p.RevisedDate, TaiwanTime.Now), CancellationToken.None);
	}
}
