using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Services.MKT;

namespace tHerdBackend.SharedApi.Controllers.Module.MKT
{
    [ApiController]
    [Route("api/mkt/[controller]")]
    [Authorize]
    public class MktGameRecordController : ControllerBase
    {
        private readonly IMktGameRecordService _service;
        private readonly ICurrentUser _me;
        private readonly ILogger<MktGameRecordController> _logger;

        public MktGameRecordController(IMktGameRecordService service, ICurrentUser me, ILogger<MktGameRecordController> logger)
        {
            _service = service;
            _me = me;
            _logger = logger;
        }

        /// <summary>
        /// 取得今日遊戲紀錄（檢查是否已玩過）
        /// </summary>
        [HttpGet("{userNumberId}")]
        public async Task<IActionResult> GetTodayRecord(int userNumberId)
        {
            // 只能查自己的紀錄
            if (userNumberId != _me.UserNumberId)
                return StatusCode(StatusCodes.Status403Forbidden, new { played = false, message = "只能查詢自己的遊戲紀錄" });

            try
            {
                var record = await _service.GetTodayRecordAsync(userNumberId);

                if (record == null)
                {
                    return Ok(new
                    {
                        played = false,
                        message = "今日尚未遊玩",
                        record = (object?)null
                    });
                }

                return Ok(new
                {
                    played = true,
                    message = "今日已玩過遊戲",
                    record
                });
            }
            catch (Exception ex)
            {
                // 例外內容只寫 log，不回給前端
                _logger.LogError(ex, "Get game record failed");
                return StatusCode(500, new
                {
                    played = false,
                    message = "查詢失敗，請稍後再試"
                });
            }
        }


        /// <summary>
        /// 新增一筆遊戲紀錄
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] MktGameRecordDto dto)
        {
            if (dto == null)
                return BadRequest(new { success = false, message = "請提供遊戲結果" });

            // 會員一律用登入資訊，不採用請求帶來的編號
            if (_me.UserNumberId <= 0)
                return Unauthorized(new { success = false, message = "請先登入會員" });
            dto.UserNumberId = _me.UserNumberId;

            try
            {
                var result = await _service.CreateRecordAsync(dto);

                return Ok(new
                {
                    success = true,
                    message = "遊戲紀錄已建立，恭喜獲得優惠券！",
                    data = result
                });
            }
            catch (InvalidOperationException ex)
            {
                // 今日已玩過、分數不合法屬於預期情況，回 400
                return BadRequest(new
                {
                    success = false,
                    message = ex.Message,
                    data = (object?)null
                });
            }
            catch (Exception ex)
            {
                // 其他未預期錯誤才用 500；例外內容只寫 log
                _logger.LogError(ex, "Create game record failed");
                return StatusCode(500, new
                {
                    success = false,
                    message = "建立遊戲紀錄時發生錯誤，請稍後再試"
                });
            }
        }

    }
}
