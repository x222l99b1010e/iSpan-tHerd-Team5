using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Infra.Helpers;

namespace tHerdBackend.SYS.Rcl.Areas.SYS.Controllers
{
    /// <summary>
    /// 共用上傳端點（各模組的上傳視窗都呼叫這裡）與測試頁。
    /// 檢查與寫入都在 <see cref="BaseUploadController"/>：代號白名單、副檔名與類型、大小。
    /// </summary>
    [Area("SYS")]
    [Route("SYS/[controller]/[action]")]
    public class UploadTestController : BaseUploadController
    {
        private const string MODULE_ID = "SYS";
        private const string PROG_ID = "UploadTest";

        private readonly ILogger<UploadTestController> _logger;

        public UploadTestController(ISysAssetFileService frepo, IWebHostEnvironment env, ILogger<UploadTestController> logger)
            : base(frepo, env, logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// 通用上傳 API，可跨模組呼叫
        /// 前端呼叫：POST /SYS/UploadTest/SaveFiles
        /// </summary>
        [HttpPost]
        [RequestSizeLimit(100_000_000)]
        public async Task<IActionResult> SaveFiles(
            [FromForm] string moduleId,
            [FromForm] string progId,
            [FromForm] bool isExternal,
            CancellationToken ct)
        {
            var outcome = await HandleUploadAsync(moduleId, progId, isExternal, ct);

            if (!outcome.Success)
                return BadRequest(new { success = false, message = outcome.Message });

            return Json(new { success = true, message = outcome.Message });
        }

        /// <summary>
        /// 測試頁：顯示測試資料夾的檔案
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var files = await _fileService.GetFilesByProg(MODULE_ID, PROG_ID);
            return View(files);
        }

        [HttpGet]
        public async Task<IActionResult> GetFilesByProg(string? moduleId, string? progId, bool json = false)
        {
            moduleId = string.IsNullOrWhiteSpace(moduleId) ? MODULE_ID : moduleId;
            progId = string.IsNullOrWhiteSpace(progId) ? PROG_ID : progId;

            if (AssetUploadRules.CheckSegments(moduleId, progId) != null)
                return BadRequest("模組或程式代號不正確");

            try
            {
                var files = await _fileService.GetFilesByProg(moduleId, progId);

                if (json)
                    return Json(files); // 使用原本的 DTO 命名

                return PartialView("_FileListPartial", files);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "讀取檔案列表失敗 {ModuleId}/{ProgId}", moduleId, progId);
                return StatusCode(500, "伺服器內部錯誤，請稍後再試。");
            }
        }
    }
}
