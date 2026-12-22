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
        public UploadTestController(ISysAssetFileService frepo, IWebHostEnvironment env, ILogger<UploadTestController> logger)
            : base(frepo, env, logger)
        {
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

            return Json(new { success = true, message = outcome.Message, fileIds = outcome.FileIds });
        }

        /// <summary>測試頁：上傳並列出測試資料夾的檔案</summary>
        [HttpGet]
        public IActionResult Index() => View();

        /// <summary>某個模組、程式底下的檔案，分頁回傳（選擇圖片視窗與測試頁用）</summary>
        [HttpGet]
        public async Task<IActionResult> GetFilesByProg([FromQuery] ImageFilterQueryDto query, CancellationToken ct)
        {
            if (AssetUploadRules.CheckSegments(query.ModuleId, query.ProgId) is { } error)
                return BadRequest(new { success = false, message = error });

            var page = await _fileService.GetPagedFilesAsync(query, ct);
            return Json(new
            {
                total = page.TotalCount,
                pageIndex = page.PageIndex,
                pageSize = page.PageSize,
                items = page.Items.Select(f => new { f.FileId, f.FileUrl, f.MimeType, f.AltText, f.Caption, f.IsActive })
            });
        }
    }
}
