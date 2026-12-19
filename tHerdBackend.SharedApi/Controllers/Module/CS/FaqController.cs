using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Core.ValueObjects;

namespace tHerdBackend.SharedApi.Controllers.Module.CS
{
	/// <summary>常見問題（FAQ）查詢、搜尋與回饋。錯誤只記 log，對外回固定訊息。</summary>
	[ApiController]
	[Authorize]
	[Route("api/cs/[controller]")]
	public class FaqsController : ControllerBase
	{
		private const string LoadFailed = "讀取常見問題失敗，請稍後再試";

		private readonly IFaqService _service;
		private readonly ILogger<FaqsController> _logger;

		public FaqsController(IFaqService service, ILogger<FaqsController> logger)
		{
			_service = service;
			_logger = logger;
		}

		/// <summary>取得分類＋FAQ 列表（僅啟用）</summary>
		[HttpGet("list")]
		[AllowAnonymous]
		public async Task<IActionResult> GetListAsync()
		{
			try
			{
				var data = await _service.GetListAsync();
				return Ok(ApiResponse<List<CategoryWithFaqsDto>>.Ok(data));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "讀取 FAQ 列表失敗");
				return StatusCode(500, ApiResponse<string>.Fail(LoadFailed));
			}
		}

		/// <summary>搜尋 FAQ（標題/內容/關鍵字）</summary>
		[HttpGet("search")]
		[AllowAnonymous]
		public async Task<IActionResult> SearchAsync([FromQuery] string? q)
		{
			try
			{
				var data = await _service.SearchAsync(q ?? "");
				return Ok(ApiResponse<List<FaqSearchDto>>.Ok(data));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "搜尋 FAQ 失敗");
				return StatusCode(500, ApiResponse<string>.Fail(LoadFailed));
			}
		}

		/// <summary>回報 FAQ 是否有幫助（會員編號取自登入身分）</summary>
		[HttpPost("feedback")]
		public async Task<IActionResult> FeedbackAsync([FromBody] FaqFeedbackIn dto)
		{
			if (dto == null)
				return BadRequest(ApiResponse<string>.Fail("資料不完整"));

			dto.UserId = int.TryParse(User.FindFirst("user_number_id")?.Value, out var uid) && uid > 0 ? uid : null;

			try
			{
				await _service.AddFeedbackAsync(dto);
				return Ok(ApiResponse<object>.Ok(new { ok = true }, "新增成功"));
			}
			catch (UserFacingException ex)
			{
				return BadRequest(ApiResponse<string>.Fail(ex.Message));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "寫入 FAQ 回饋失敗");
				return StatusCode(500, ApiResponse<string>.Fail("送出失敗，請稍後再試"));
			}
		}

		/// <summary>輸入關鍵字取得建議（自動完成，最多 20 筆）</summary>
		[HttpGet("suggest")]
		[AllowAnonymous]
		public async Task<IActionResult> SuggestAsync([FromQuery] string? q, [FromQuery] int limit = 6)
		{
			try
			{
				var data = await _service.SuggestAsync(q ?? "", limit);
				return Ok(ApiResponse<IEnumerable<FaqSuggestDto>>.Ok(data));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "FAQ 建議查詢失敗");
				return StatusCode(500, ApiResponse<string>.Fail(LoadFailed));
			}
		}

		/// <summary>取得 FAQ 單筆詳情</summary>
		[HttpGet("{id:int}")]
		[AllowAnonymous]
		public async Task<IActionResult> GetDetailAsync([FromRoute] int id)
		{
			try
			{
				var data = await _service.GetDetailAsync(id);
				if (data is null) return NotFound(ApiResponse<string>.Fail("找不到資料"));
				return Ok(ApiResponse<FaqDetailDto>.Ok(data));
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "讀取 FAQ {FaqId} 失敗", id);
				return StatusCode(500, ApiResponse<string>.Fail(LoadFailed));
			}
		}
	}
}
