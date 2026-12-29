using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.CS;
using tHerdBackend.SharedApi.Infrastructure;

namespace tHerdBackend.SharedApi.Controllers.Module.CS
{
	/// <summary>客服表單與會員自己的客服紀錄。客服處理工單只在後台</summary>
	[ApiController]
	[Route("api/cs/tickets")]
	[Authorize]
	public class TicketsController : ControllerBase
	{
		private readonly TicketService _tickets;
		private readonly ICurrentUserService _user;

		public TicketsController(TicketService tickets, ICurrentUserService user)
		{
			_tickets = tickets;
			_user = user;
		}

		[HttpGet("categories")]
		[AllowAnonymous]
		public async Task<ApiResponse<List<FaqCategoryDto>>> GetCategories(CancellationToken ct)
			=> ApiResponse<List<FaqCategoryDto>>.Ok(await _tickets.GetCategoriesAsync(ct));

		/// <summary>訪客也可以送</summary>
		[HttpPost]
		[AllowAnonymous]
		[RequestSizeLimit(6_000_000)]
		[EnableRateLimiting(RateLimits.Submit)]
		public async Task<ApiResponse<TicketCreatedDto>> Create([FromForm] TicketFormDto form, IFormFile? image, CancellationToken ct)
			=> ApiResponse<TicketCreatedDto>.Ok(await _tickets.CreateAsync(form, image, _user.TryGetUserNumberId(), ct));

		[HttpGet]
		public async Task<ApiResponse<PagedResult<TicketSummaryDto>>> Mine([FromQuery] int page = 1, CancellationToken ct = default)
			=> ApiResponse<PagedResult<TicketSummaryDto>>.Ok(await _tickets.GetMineAsync(_user.GetRequiredUserNumberId(), page, ct));

		[HttpGet("{id:int}")]
		public async Task<IActionResult> Find(int id, CancellationToken ct)
			=> await _tickets.FindMineAsync(id, _user.GetRequiredUserNumberId(), ct) is { } ticket
				? Ok(ApiResponse<TicketViewDto>.Ok(ticket))
				: NotFound(ApiResponse<TicketViewDto>.Fail("找不到這筆客服紀錄"));

		[HttpPost("{id:int}/messages")]
		[EnableRateLimiting(RateLimits.Submit)]
		public async Task<ApiResponse<object>> FollowUp(int id, TicketFollowUpDto form, CancellationToken ct)
		{
			await _tickets.FollowUpAsync(id, _user.GetRequiredUserNumberId(), form.Message, ct);
			return ApiResponse<object>.Ok(null!, "已經送出");
		}
	}
}
