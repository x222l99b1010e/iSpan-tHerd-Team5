using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Payments;

namespace tHerdBackend.Services.CNT
{
	/// <summary>
	/// 付費文章 – 購買流程 Service
	/// </summary>
	public class CntPurchaseService : ICntPurchaseService
	{
		/// <summary>文章「已發佈」的狀態碼（CNT_Page.Status）</summary>
		private const string PublishedStatus = "1";

		private readonly ICntPurchaseRepository _purchaseRepo;
		private readonly tHerdDBContext _db;
		private readonly LinePayClient _linePay;
		private readonly ILogger<CntPurchaseService> _logger;

		public CntPurchaseService(
			ICntPurchaseRepository purchaseRepo,
			tHerdDBContext db,
			LinePayClient linePay,
			ILogger<CntPurchaseService> logger)
		{
			_purchaseRepo = purchaseRepo;
			_db = db;
			_linePay = linePay;
			_logger = logger;
		}

		/// <summary>
		/// 建立或重用購買紀錄
		/// 1. 若會員對該文章已有紀錄：
		///    - 已付款：直接回傳（IsPaid = true）
		///    - 未付款：售價沒變就沿用該筆訂單，售價變了就另建一筆新的
		/// 2. 若沒有紀錄：建立一筆新的 pending 訂單
		/// </summary>
		public async Task<PurchaseSummaryDto> CreateOrReusePurchaseAsync(
			int pageId,
			int userNumberId,
			string paymentMethod,
			CancellationToken ct = default)
		{
			// 目前只串了 LINE Pay；其他付款方式不建立購買紀錄
			var method = (paymentMethod ?? "LINEPAY").Trim().ToUpperInvariant();
			if (method != "LINEPAY")
				throw new UserFacingException("目前只支援 LINE Pay 付款");

			// 0) 先把文章抓出來，拿 Title / Price / IsPaidContent，而且必須是已發佈的文章
			var page = await _db.CntPages
				.AsNoTracking()
				.Where(p => p.PageId == pageId)
				.Select(p => new { p.PageId, p.Title, p.Status, p.IsDeleted, p.IsPaidContent, p.Price })
				.FirstOrDefaultAsync(ct);

			if (page == null || page.IsDeleted || page.Status != PublishedStatus)
				throw new UserFacingException("找不到這篇文章");

			if (!page.IsPaidContent)
				throw new UserFacingException("這篇文章不是付費內容，不需要購買");

			var price = page.Price ?? 0m;
			if (price <= 0 || price != decimal.Truncate(price))
				throw new UserFacingException("這篇文章的售價尚未設定，暫時無法購買");

			// 1) 查這個會員 + 這篇文章有沒有舊訂單
			var summary = await _purchaseRepo.GetByUserAndPageAsync(
				userNumberId, pageId, ct);

			// 售價變過的未付款舊訂單不沿用（金額要和現在的售價一致）
			if (summary != null && !summary.IsPaid && summary.Amount != price)
				summary = null;

			// 1-1) 沒有就建立一筆新的 pending 訂單
			if (summary == null)
			{
				summary = await _purchaseRepo.CreateAsync(
					userNumberId,
					pageId,
					price,
					method,
					ct);
			}

			// 2) 如果已經是已付款訂單，就不用再叫金流，直接回傳
			if (summary.IsPaid)
			{
				return summary;
			}

			// 3) 付款方式是 LINEPAY，就去 LINE Pay 建立付款請求
			var result = await _linePay.RequestPaymentAsync(
				summary.PurchaseId,
				summary.PageId,
				page.Title ?? $"文章 {summary.PageId}",
				summary.Amount,
				ct);

			// 把 transactionId 記到 DB，但還是標記成 PENDING（尚未真正付款）
			await _purchaseRepo.UpdatePaymentAsync(
				summary.PurchaseId,
				isPaid: false,
				paymentStatus: "PENDING",
				gatewayTransactionId: result.TransactionId,
				ct);

			// 把付款網址塞回 DTO，前端就可以拿來 redirect
			summary.PaymentUrl = result.PaymentUrl;
			summary.PaymentStatus = "PENDING";

			return summary;
		}

		/// <summary>
		/// 會員中心：「我買過的文章」列表
		/// </summary>
		public Task<IReadOnlyList<PurchasedArticleDto>> GetPurchasedArticlesAsync(
			int userNumberId,
			CancellationToken ct = default)
		{
			return _purchaseRepo.GetPaidByUserAsync(userNumberId, ct);
		}

		/// <summary>
		/// LINE Pay 付款回呼。回呼網址是匿名的（LINE Pay 不會帶登入資訊），
		/// 所以不能相信網址上的任何值：交易編號要和建立付款時記下的一樣，而且一定向 LINE Pay 確認成功才算付款。
		/// </summary>
		public async Task<PurchaseConfirmOutcome> ConfirmLinePayAsync(
			int purchaseId,
			string transactionId,
			CancellationToken ct = default)
		{
			transactionId = (transactionId ?? "").Trim();

			var rec = purchaseId > 0 ? await _purchaseRepo.GetRecordAsync(purchaseId, ct) : null;
			if (rec == null)
				return new PurchaseConfirmOutcome { Result = PurchaseConfirmResult.NotFound };

			PurchaseConfirmOutcome Outcome(PurchaseConfirmResult r) =>
				new() { Result = r, PageId = rec.PageId };

			// 已付款：不再呼叫金流（重新整理回呼網址是安全的）
			if (rec.IsPaid)
				return Outcome(PurchaseConfirmResult.AlreadyPaid);

			if (!string.Equals(rec.PaymentMethod, "LINEPAY", StringComparison.OrdinalIgnoreCase) ||
				string.IsNullOrEmpty(rec.GatewayTransactionId) ||
				!string.Equals(rec.GatewayTransactionId, transactionId, StringComparison.Ordinal))
			{
				_logger.LogWarning("LINE Pay 回呼的交易編號和紀錄不符：PurchaseId={PurchaseId}", purchaseId);
				return Outcome(PurchaseConfirmResult.TransactionMismatch);
			}

			string returnCode;
			try
			{
				// 金額用資料庫記下的，不是網址上的
				returnCode = await _linePay.ConfirmAsync(transactionId, rec.Amount, ct);
			}
			catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
				or InvalidOperationException or JsonException or KeyNotFoundException)
			{
				_logger.LogError(ex, "LINE Pay 確認付款失敗：PurchaseId={PurchaseId}", purchaseId);
				return Outcome(PurchaseConfirmResult.GatewayError);
			}

			if (returnCode != "0000")
			{
				_logger.LogWarning("LINE Pay 回覆付款不成立：PurchaseId={PurchaseId}, ReturnCode={ReturnCode}", purchaseId, returnCode);
				await _purchaseRepo.UpdatePaymentAsync(purchaseId, false, "FAILED", rec.GatewayTransactionId, ct);
				return Outcome(PurchaseConfirmResult.GatewayRejected);
			}

			try
			{
				await _purchaseRepo.UpdatePaymentAsync(purchaseId, true, "PAID", transactionId, ct);
			}
			catch (DbUpdateException ex)
			{
				// 同一會員、同一篇文章只能有一筆已付款（唯一索引）；碰到代表已經買過
				_logger.LogError(ex, "寫入已付款狀態失敗（可能已有另一筆已付款紀錄）：PurchaseId={PurchaseId}", purchaseId);
				return Outcome(PurchaseConfirmResult.AlreadyPaid);
			}

			return Outcome(PurchaseConfirmResult.Paid);
		}

		/// <summary>開發用：把自己的待付款紀錄直接標記為已付款（不經過金流）。</summary>
		public async Task<bool> MockPayAsync(
			int purchaseId,
			int userNumberId,
			CancellationToken ct = default)
		{
			var rec = purchaseId > 0 ? await _purchaseRepo.GetRecordAsync(purchaseId, ct) : null;
			if (rec == null || rec.UserNumberId != userNumberId || rec.IsPaid)
				return false;

			return await _purchaseRepo.UpdatePaymentAsync(purchaseId, true, "PAID", "MOCK", ct);
		}
	}
}
