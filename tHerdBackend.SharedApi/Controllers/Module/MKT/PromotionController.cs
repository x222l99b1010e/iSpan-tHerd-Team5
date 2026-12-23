using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.ValueObjects;

namespace tHerdBackend.SharedApi.Controllers.Module.MKT
{
    [ApiController]
    [Route("api/promotion")]
    [Authorize]
    public class PromotionController : ControllerBase
    {
        private readonly IMktPromotionService _service;
        private readonly ICurrentUser _me;
        private readonly ILogger<PromotionController> _logger;

        public PromotionController(IMktPromotionService service, ICurrentUser me, ILogger<PromotionController> logger)
        {
            _service = service;
            _me = me;
            _logger = logger;
        }

        /// <summary>
        /// 計算優惠券折扣金額
        /// </summary>
        [HttpPost("calculate")]
        public async Task<IActionResult> Calculate([FromBody] PromotionCalculateRequestDto dto)
        {
            try
            {
                if (dto == null)
                    return BadRequest(ApiResponse<string>.Fail("請提供正確的請求內容"));

                // 會員一律用登入資訊，不採用請求帶來的編號
                if (_me.UserNumberId <= 0)
                    return Unauthorized(ApiResponse<string>.Fail("請先登入會員"));
                dto.UserNumberId = _me.UserNumberId;

                var result = await _service.CalculatePromotionAsync(dto);

                // ✅ 根據服務回傳的 success 狀態來決定 ApiResponse
                if (result.Success)
                    return Ok(ApiResponse<object>.Ok(result.Data, result.Message));

                return Ok(ApiResponse<object>.Fail(result.Message));
            }
            catch (Exception ex)
            {
                // 例外內容只寫 log，不回給前端
                _logger.LogError(ex, "Promotion calculate failed");
                return StatusCode(500, ApiResponse<string>.Fail("折扣試算失敗，請稍後再試"));
            }
        }
    }
}
