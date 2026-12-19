using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SYS;

namespace tHerdBackend.SYS.Rcl.Areas.SYS.Controllers
{
    /// <summary>
    /// 圖片管理（資料夾、檔案資訊、批次操作）。
    /// 圖片只做軟刪除，不會動 Cloudinary 上的檔案（D3）；輸入檢查在 <see cref="ISysAssetFileService"/>。
    /// </summary>
    [Area("SYS")]
    public class ImagesController : Controller
    {
        private const int MaxPartialBodyBytes = 1_000_000;
        private const int MaxPartialFiles = 200;
        private const string SaveFailedMessage = "儲存失敗，請稍後再試";

        private readonly ISysAssetFileService _frepo;
        private readonly ILogger<ImagesController> _logger;

        public ImagesController(ISysAssetFileService frepo, ILogger<ImagesController> logger)
        {
            _frepo = frepo;
            _logger = logger;
        }

        // === 頁面 ===
        public IActionResult Index() => View();

        public class FileListWrapper
        {
            public List<SimpleAssetFileDto> Files { get; set; } = new();
        }

        /// <summary>
        /// 把前端傳來的檔案清單轉成共用的檔案清單畫面（只輸出畫面，不存資料）。
        /// 本文最多 1 MB、最多 200 筆；格式不對回 400。
        /// </summary>
        [HttpPost]
        [IgnoreAntiforgeryToken]
        [RequestSizeLimit(MaxPartialBodyBytes)]
        public async Task<IActionResult> RenderFileListPartial()
        {
            List<SimpleAssetFileDto>? files;
            try
            {
                using var reader = new StreamReader(Request.Body);
                var body = await reader.ReadToEndAsync();

                // 若前端不小心多包一層字串（例如 "\"{...}\""）
                if (body.StartsWith("\"") && body.EndsWith("\""))
                    body = JsonSerializer.Deserialize<string>(body)!;

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    Converters = { new FlexibleStringConverter() }
                };

                files = JsonSerializer.Deserialize<FileListWrapper>(body, options)?.Files;
            }
            catch (JsonException)
            {
                return BadRequest("資料格式不正確");
            }

            if (files == null || !files.Any())
                return PartialView("_FileListPartial", new List<SysAssetFileDto>());

            var mapped = files.Take(MaxPartialFiles).Select(f => new SysAssetFileDto
            {
                FileId = f.FileId,
                FileUrl = f.FileUrl,
                MimeType = f.MimeType ?? "image/jpeg",
                AltText = f.AltText ?? "",
                Caption = f.Caption ?? "",
                IsActive = f.IsActive,
                CreatedDate = DateTime.Now,
                FileKey = "",
                IsExternal = false,
                FolderPaths = new List<FolderLevelItem>()
            }).ToList();

            return PartialView("_FileListPartial", mapped);
        }

        // ============================================================
        // 資料夾結構與查詢
        // ============================================================

        [HttpGet]
        public async Task<IActionResult> GetTreeData()
            => Json(await _frepo.GetTreeData());

        [HttpGet]
        public async Task<IActionResult> GetBreadcrumbPath(int folderId)
            => Json(await _frepo.GetBreadcrumbPath(folderId));

        [HttpGet]
        public async Task<IActionResult> GetPagedFolderItems(
            int? parentId = null,
            string? keyword = "",
            int? start = null,
            int? length = null,
            int draw = 1,
            string? orderColumn = "Name",
            string? orderDir = "asc")
            => Json(await _frepo.GetPagedFolderItems(parentId, keyword, start, length, draw, orderColumn, orderDir));

        [HttpPost]
        public async Task<IActionResult> CreateFolder([FromBody] SysFolderDto dto)
            => dto == null
                ? Json(new { success = false, message = "資料格式不正確" })
                : Json(await _frepo.CreateFolderAsync(dto.FolderName, dto.ParentId));

        [HttpPost]
        public async Task<IActionResult> RenameFolder([FromBody] SysFolderDto dto)
            => Json(await _frepo.RenameFolder(dto));

        [HttpGet]
        public async Task<IActionResult> GetAllFolders()
            => Json(await _frepo.GetAllFolders());

        [HttpPost]
        public async Task<IActionResult> MoveToFolder([FromBody] MoveRequestDto dto)
            => Json(await _frepo.MoveToFolder(dto));

        // ============================================================
        // 🖼️ 圖片檔案操作
        // ============================================================

        [HttpGet]
        public async Task<IActionResult> GetFileDetail(int fileId)
        {
            var res = await _frepo.GetFileById(fileId);
            return Json(new
            {
                success = res != null,
                data = res
            });
        }

        [HttpPost]
        public async Task<IActionResult> UpdateFile([FromBody] SysAssetFileDto dto, CancellationToken ct)
            => Json(await _frepo.UpdateImageMeta(dto, ct));

        /// <summary>
        /// 照片資訊即時更新
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        [HttpPost]
        public async Task<IActionResult> UpdateFileMetaField([FromBody] FileMetaUpdateDto model)
        {
            try
            {
                await _frepo.UpdateFileMetaField(model);
                return Json(new { success = true });
            }
            catch (UserFacingException ex)
            {
                // 輸入不合法或找不到檔案：訊息本來就是給使用者看的
                return Json(new { success = false, message = ex.Message });
            }
            catch (Exception ex)
            {
                // 其他錯誤只記 log，確保回傳 JSON 而不是 .NET 例外字串
                _logger.LogError(ex, "即時更新圖片欄位失敗 FileId={FileId}", model?.FileId);
                return Json(new { success = false, message = SaveFailedMessage });
            }
        }

        [HttpPost]
        public async Task<IActionResult> DeleteFile(int? fileId, CancellationToken ct)
        {
            if (fileId == null)
                return Json(new { success = false, message = "請選擇檔案" });

            var result = await _frepo.DeleteImage(fileId.Value, ct);

            // Service 回傳匿名物件 { success, message }
            var json = JsonSerializer.SerializeToElement(result);
            var success = json.TryGetProperty("success", out var s) && s.ValueKind == JsonValueKind.True;
            var message = json.TryGetProperty("message", out var m) ? m.GetString() : null;

            return Json(new
            {
                success,
                status = success ? "ok" : "error",
                message = message ?? "未知狀態"
            });
        }

        // ============================================================
        // ⚙️ 批次操作
        // ============================================================

        [HttpPost]
        public async Task<IActionResult> BatchSetActive([FromBody] BatchActiveRequest req)
            => Json(await _frepo.BatchSetActive(req));

        [HttpPost]
        public async Task<IActionResult> BatchDelete([FromBody] List<int> ids)
        {
            var result = await _frepo.BatchDelete(ids);

            // 確保即使部分刪除也回傳 200，不要拋例外
            return Json(result);
        }

        // === 刪除資料夾（只允許刪除空資料夾） ===
        [HttpPost]
        public async Task<IActionResult> DeleteFolder([FromBody] int folderId)
            => Json(await _frepo.DeleteFolder(folderId));
    }
}
