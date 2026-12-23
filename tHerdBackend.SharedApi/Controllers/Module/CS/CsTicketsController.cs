using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.SharedApi.Infrastructure;

/// <summary>
/// 前台客服工單。全部工單清單與客服回覆只在後台（CS／CsTickets）操作，這裡不提供。
/// </summary>
[ApiController]
[Route("api/cs/[controller]")]
public class CsTicketsController : ControllerBase
{
    private readonly ICsTicketService _service;
    private readonly IFaqService _faqService;
    private readonly ILogger<CsTicketsController> _logger;

    public CsTicketsController(ICsTicketService service, IFaqService faqService, ILogger<CsTicketsController> logger)
    {
        _service = service;
        _faqService = faqService;
        _logger = logger;
    }

    /// <summary>取得「我的工單」清單（前台會員使用）</summary>
    [HttpGet("my")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<IEnumerable<TicketsDto>>>> GetMyTickets()
    {
        if (CurrentUserNumberId() is not int userNumberId)
            return BadRequest(ApiResponse<string>.Fail("Token 無效或遺失 user_number_id"));

        var data = await _service.GetByUserIdAsync(userNumberId);
        return ApiResponse<IEnumerable<TicketsDto>>.Ok(data);
    }

    /// <summary>查詢單筆工單（只能查自己的工單）</summary>
    [HttpGet("{ticketId:int}")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<TicketOut>>> GetById(int ticketId)
    {
        if (CurrentUserNumberId() is not int userNumberId)
            return BadRequest(ApiResponse<string>.Fail("Token 無效或遺失 user_number_id"));

        var ticket = await _service.GetTicketForUserAsync(ticketId, userNumberId);
        if (ticket == null)
            return NotFound(ApiResponse<string>.Fail("找不到該工單"));

        return ApiResponse<TicketOut>.Ok(ticket);
    }

    /// <summary>查詢單筆工單的對話紀錄（只能查自己的工單）</summary>
    [HttpGet("{ticketId:int}/messages")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<IEnumerable<TicketMessageDto>>>> GetMessages(int ticketId)
    {
        if (CurrentUserNumberId() is not int userNumberId)
            return BadRequest(ApiResponse<string>.Fail("Token 無效或遺失 user_number_id"));

        var messages = await _service.GetMessagesForUserAsync(ticketId, userNumberId);
        if (messages == null)
            return NotFound(ApiResponse<string>.Fail("找不到該工單"));

        return ApiResponse<IEnumerable<TicketMessageDto>>.Ok(messages);
    }

    /// <summary>
    /// 建立新客服工單（訪客也可以，上傳 1 張附件圖片）。
    /// 會員編號只看登入身分；表單裡的 userId、priority 不採用。
    /// </summary>
    [HttpPost("create")]
    [AllowAnonymous]
    [RequestSizeLimit(6_000_000)]
    [EnableRateLimiting(RateLimits.Submit)]
    public async Task<ActionResult<ApiResponse<object>>> CreateAsync([FromForm] TicketIn dto, IFormFile? image)
    {
        var userNumberId = CurrentUserNumberId();
        var accountEmail = userNumberId.HasValue ? User.FindFirst("email")?.Value : null;

        try
        {
            var id = await _service.CreateAsync(dto, image, userNumberId, accountEmail);
            return ApiResponse<object>.Ok(new { ticketId = id }, "建立成功");
        }
        catch (UserFacingException ex)
        {
            return BadRequest(ApiResponse<string>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "建立客服工單失敗");
            return StatusCode(500, ApiResponse<string>.Fail("建立工單失敗，請稍後再試"));
        }
    }

    /// <summary>取得 FAQ 問題分類（供工單下拉選單用）</summary>
    [HttpGet("categories")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<IEnumerable<FaqCategoryDto>>>> GetCategoriesAsync()
    {
        var data = await _faqService.GetActiveCategoriesAsync();
        return ApiResponse<IEnumerable<FaqCategoryDto>>.Ok(data);
    }

    private int? CurrentUserNumberId()
    {
        if (User.Identity?.IsAuthenticated != true) return null;
        var claim = User.FindFirst("user_number_id")?.Value;
        return int.TryParse(claim, out var id) && id > 0 ? id : null;
    }
}
