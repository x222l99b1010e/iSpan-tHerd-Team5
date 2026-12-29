using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.CNT;
using tHerdBackend.Services.Common;
using tHerdBackend.SharedApi.Infrastructure;

namespace tHerdBackend.SharedApi.Controllers.Module.CNT
{
	/// <summary>購買付費文章</summary>
	[ApiController]
	[Route("api/cnt")]
	[Authorize]
	public class ArticlePurchasesController : ControllerBase
	{
		private readonly ArticlePurchaseService _purchases;
		private readonly ICurrentUserService _user;
		private readonly FrontSite _site;

		public ArticlePurchasesController(ArticlePurchaseService purchases, ICurrentUserService user, FrontSite site)
		{
			_purchases = purchases;
			_user = user;
			_site = site;
		}

		[HttpPost("articles/{id:int}/purchase")]
		[EnableRateLimiting(RateLimits.Submit)]
		public async Task<ApiResponse<StartPurchaseResult>> Start(int id, CancellationToken ct)
			=> ApiResponse<StartPurchaseResult>.Ok(await _purchases.StartAsync(id, _user.GetRequiredUserNumberId(), ct));

		[HttpGet("purchases")]
		public async Task<ApiResponse<PagedResult<PurchasedArticleDto>>> Mine([FromQuery] int page = 1, [FromQuery] int pageSize = 12, CancellationToken ct = default)
			=> ApiResponse<PagedResult<PurchasedArticleDto>>.Ok(await _purchases.GetPurchasedAsync(_user.GetRequiredUserNumberId(), page, pageSize, ct));

		/// <summary>會員在 LINE Pay 同意付款後由瀏覽器導回來，不會帶登入憑證</summary>
		[HttpGet("payments/linepay/confirm")]
		[AllowAnonymous]
		public async Task<IActionResult> Confirm([FromQuery] int purchaseId, [FromQuery] string? transactionId, CancellationToken ct)
		{
			var (outcome, pageId) = await _purchases.ConfirmAsync(purchaseId, transactionId, ct);
			return BackToArticle(pageId, outcome);
		}

		/// <summary>會員在 LINE Pay 按取消。購買紀錄不用改，下次可以重新付款</summary>
		[HttpGet("payments/linepay/cancel")]
		[AllowAnonymous]
		public async Task<IActionResult> Cancel([FromQuery] int purchaseId, CancellationToken ct)
			=> BackToArticle(await _purchases.FindPageIdAsync(purchaseId, ct), PurchaseOutcome.Cancelled);

		private RedirectResult BackToArticle(int? pageId, PurchaseOutcome outcome)
			=> Redirect(_site.Url($"{(pageId == null ? "/cnt/articles" : $"/cnt/article/{pageId}")}?payment={outcome.ToString().ToLowerInvariant()}"));
	}
}
