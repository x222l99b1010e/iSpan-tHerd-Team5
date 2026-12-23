using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Infra.Models;



namespace tHerdBackend.SharedApi.Controllers.Module.CNT
{
	[ApiController]
	[Route("api/cnt")]
	[Authorize]
	public class CntPurchaseController : ControllerBase
	{
		private readonly ICntPurchaseService _svc;
		private readonly tHerdDBContext _db;
		private readonly IConfiguration _cfg;
		private readonly IWebHostEnvironment _env;
		private readonly ILogger<CntPurchaseController> _logger;

		public CntPurchaseController(
			ICntPurchaseService svc,
			tHerdDBContext db,
			IConfiguration cfg,
			IWebHostEnvironment env,
			ILogger<CntPurchaseController> logger)
		{
			_svc = svc;
			_db = db;
			_cfg = cfg;
			_env = env;
			_logger = logger;
		}

		/// <summary>付款完成、取消後導回的前台網址（設定值 Cnt:FrontBaseUrl，沒設就用本機前台）</summary>
		private string FrontBaseUrl =>
			(_cfg["Cnt:FrontBaseUrl"] ?? "http://localhost:5173").TrimEnd('/');

		// 建立 / 重新使用購買紀錄
		[HttpPost("articles/{id:int}/purchase")]
		public async Task<ActionResult<PurchaseSummaryDto>> CreatePurchase(
				[FromRoute] int id,
				[FromBody] CreatePurchaseRequestDto request,
				CancellationToken ct)
		{
			if (!TryGetCurrentUserNumberId(out var userNumberId))
				return Unauthorized();

			try
			{
				var dto = await _svc.CreateOrReusePurchaseAsync(
					id,
					userNumberId,
					request?.PaymentMethod ?? "LINEPAY",
					ct);

				return Ok(dto);
			}
			catch (UserFacingException ex)
			{
				return BadRequest(new { message = ex.Message });
			}
			catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
				or InvalidOperationException or System.Text.Json.JsonException or KeyNotFoundException)
			{
				// 金流連不上、逾時或回應不正常：只記 log，回固定訊息
				_logger.LogError(ex, "建立付款失敗：PageId={PageId}", id);
				return StatusCode(StatusCodes.Status502BadGateway, new { message = "付款服務暫時無法使用，請稍後再試" });
			}
		}

		/// <summary>
		/// 開發用：不經過金流，把「自己的」待付款紀錄標記為已付款。
		/// 只有開發環境才存在，正式環境一律 404。
		/// </summary>
		[HttpPost("purchases/{id:int}/mock-pay")]
		public async Task<IActionResult> MockPay([FromRoute] int id, CancellationToken ct)
		{
			if (!_env.IsDevelopment())
				return NotFound();

			if (!TryGetCurrentUserNumberId(out var userNumberId))
				return Unauthorized();

			var ok = await _svc.MockPayAsync(id, userNumberId, ct);
			return ok ? NoContent() : NotFound();
		}

		// LINE Pay 付款成功後的 callback
		// LINE Pay 的回呼不會帶 JWT，所以必須 AllowAnonymous；
		// 也因此不能相信網址上的值，是否真的付款由伺服器向 LINE Pay 確認（見 ConfirmLinePayAsync）。
		[HttpGet("payments/linepay/confirm")]
		[AllowAnonymous]
		public async Task<IActionResult> LinePayConfirm(
			[FromQuery] int purchaseId,
			[FromQuery] string? transactionId,
			[FromQuery] string? orderId,
			CancellationToken ct)
		{
			var outcome = await _svc.ConfirmLinePayAsync(purchaseId, transactionId ?? "", ct);

			switch (outcome.Result)
			{
				case PurchaseConfirmResult.Paid:
				case PurchaseConfirmResult.AlreadyPaid:
					return Redirect($"{FrontBaseUrl}/cnt/article/{outcome.PageId}?paid=1");

				case PurchaseConfirmResult.NotFound:
					return Redirect($"{FrontBaseUrl}/cnt/articles?payfail=1");

				default:
					// 交易編號不符、LINE Pay 回覆不成立、連不上 LINE Pay：回文章頁並標示付款失敗
					return Redirect($"{FrontBaseUrl}/cnt/article/{outcome.PageId}?payfail=1");
			}
		}

		[HttpGet("payments/linepay/cancel")]
		[AllowAnonymous]
		public async Task<IActionResult> LinePayCancel(
			[FromQuery] int purchaseId,
			[FromQuery] string? transactionId,
			[FromQuery] string? orderId,
			CancellationToken ct)
		{
			// 取消不會改動購買紀錄（會員可以重新付款），只導回文章頁
			var pageId = await _db.CntPurchases
				.AsNoTracking()
				.Where(x => x.PurchaseId == purchaseId)
				.Select(x => (int?)x.PageId)
				.FirstOrDefaultAsync(ct);

			if (pageId == null)
				return Redirect($"{FrontBaseUrl}/cnt/articles?cancel=1");

			return Redirect($"{FrontBaseUrl}/cnt/article/{pageId.Value}?cancel=1");
		}

		// 會員中心：我購買的文章
		[HttpGet("member/purchased-articles")]
		public async Task<ActionResult<IReadOnlyList<PurchasedArticleDto>>> GetMyPurchasedArticles(
		CancellationToken ct)
		{
			if (!TryGetCurrentUserNumberId(out var userNumberId))
				return Unauthorized();

			var items = await _svc.GetPurchasedArticlesAsync(userNumberId, ct);
			return Ok(items);
		}

		/// <summary>取得登入會員的會員編號；沒登入、找不到使用者或會員編號沒設定都回 false。</summary>
		private bool TryGetCurrentUserNumberId(out int userNumberId)
		{
			userNumberId = 0;

			// 1) token 裡有 user_number_id 就直接用
			var numClaim = User.FindFirst("user_number_id");
			if (numClaim != null && int.TryParse(numClaim.Value, out var numId) && numId > 0)
			{
				userNumberId = numId;
				return true;
			}

			// 2) 否則用 NameIdentifier 查 AspNetUsers.UserNumberId
			var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
			if (string.IsNullOrEmpty(userId))
				return false;

			var number = _db.AspNetUsers
				.AsNoTracking()
				.Where(u => u.Id == userId)
				.Select(u => (int?)u.UserNumberId)
				.FirstOrDefault();

			if (number == null || number <= 0)
				return false;

			userNumberId = number.Value;
			return true;
		}
	}
}
