using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.CS;
using tHerdBackend.SharedApi.Infrastructure;

namespace tHerdBackend.SharedApi.Controllers.Module.CS
{
	/// <summary>常見問題與智能客服，不用登入</summary>
	[ApiController]
	[Route("api/cs/faqs")]
	public class FaqsController : ControllerBase
	{
		private readonly FaqService _faqs;

		public FaqsController(FaqService faqs) => _faqs = faqs;

		[HttpGet]
		public async Task<ApiResponse<List<FaqGroupDto>>> GetAll(CancellationToken ct)
			=> ApiResponse<List<FaqGroupDto>>.Ok(await _faqs.GetGroupsAsync(ct));

		[HttpGet("search")]
		public async Task<ApiResponse<List<FaqDto>>> Search([FromQuery] string? q, [FromQuery] int limit = 20, CancellationToken ct = default)
			=> ApiResponse<List<FaqDto>>.Ok(await _faqs.SearchAsync(q, limit, ct));

		[HttpPost("ask")]
		public async Task<ApiResponse<FaqReplyDto>> Ask(FaqQuestionDto question, CancellationToken ct)
			=> ApiResponse<FaqReplyDto>.Ok(await _faqs.AskAsync(question.Message, ct));

		[HttpPost("{id:int}/feedback")]
		[EnableRateLimiting(RateLimits.Feedback)]
		public async Task<ApiResponse<object>> AddFeedback(int id, FaqFeedbackDto feedback, [FromServices] ICurrentUserService user, CancellationToken ct)
		{
			await _faqs.AddFeedbackAsync(id, feedback.IsHelpful!.Value, user.TryGetUserNumberId(), feedback.GuestId, ct);
			return ApiResponse<object>.Ok(null!, "謝謝您的回饋");
		}
	}
}
