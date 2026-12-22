using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SYS;

namespace tHerdBackend.Infra.Helpers
{
    /// <summary>
    /// 共用上傳控制器基底：雲端（Cloudinary）或本地上傳。
    /// 先檢查模組代號、檔案數量、副檔名、類型、大小與欄位長度，全部通過才寫入；任何一個不通過整批不寫。
    /// 結果用 <see cref="UploadOutcome"/> 回報，錯誤只記 log，回給使用者的是固定訊息。
    /// </summary>
    public abstract class BaseUploadController : Controller
    {
        protected const string UploadFailedMessage = "上傳失敗，請稍後再試";

        protected readonly ISysAssetFileService _fileService;
        protected readonly IWebHostEnvironment _env;
        private readonly ILogger _logger;

        protected BaseUploadController(ISysAssetFileService fileService, IWebHostEnvironment env, ILogger logger)
        {
            _fileService = fileService;
            _env = env;
            _logger = logger;
        }

        /// <param name="FileIds">存好的檔案編號，選擇圖片視窗上傳後直接幫使用者勾選</param>
        protected sealed record UploadOutcome(bool Success, string Message, IReadOnlyList<int>? FileIds = null);

        /// <summary>
        /// 上傳檔案。表單欄位：Meta[i].File、Meta[i].AltText、Meta[i].Caption。
        /// </summary>
        protected async Task<UploadOutcome> HandleUploadAsync(string moduleId, string progId, bool isExternal, CancellationToken ct = default)
        {
            try
            {
                var segmentError = AssetUploadRules.CheckSegments(moduleId, progId);
                if (segmentError != null)
                    return new UploadOutcome(false, segmentError);

                var form = await Request.ReadFormAsync(ct);

                if (form.Files.Count == 0)
                    return new UploadOutcome(false, "請至少選擇一個檔案");
                if (form.Files.Count > AssetUploadRules.MaxFilesPerRequest)
                    return new UploadOutcome(false, $"一次最多上傳 {AssetUploadRules.MaxFilesPerRequest} 個檔案");

                var uploadDto = new AssetFileUploadDto
                {
                    ModuleId = moduleId,
                    ProgId = progId,
                    IsExternal = isExternal,
                    Meta = new List<AssetFileDetailsDto>()
                };

                // 先全部檢查，沒問題才寫入
                for (int i = 0; i < form.Files.Count; i++)
                {
                    var file = form.Files[i];
                    var fileError = AssetUploadRules.CheckFile(file.FileName, file.ContentType, file.Length);
                    if (fileError != null)
                        return new UploadOutcome(false, fileError);

                    var alt = ((string?)form[$"Meta[{i}].AltText"])?.Trim();
                    var caption = ((string?)form[$"Meta[{i}].Caption"])?.Trim();
                    var metaError = AssetUploadRules.CheckMeta(alt, caption);
                    if (metaError != null)
                        return new UploadOutcome(false, metaError);

                    uploadDto.Meta.Add(new AssetFileDetailsDto
                    {
                        File = file,
                        AltText = alt,
                        Caption = caption,
                        IsActive = true
                    });
                }

                return isExternal
                    ? await UploadToCloudAsync(uploadDto, ct)
                    : await UploadToLocalAsync(uploadDto, moduleId, progId, ct);
            }
            catch (UserFacingException ex)
            {
                return new UploadOutcome(false, ex.Message);
            }
            catch (OperationCanceledException)
            {
                return new UploadOutcome(false, "上傳已取消");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "上傳失敗 {ModuleId}/{ProgId}", moduleId, progId);
                return new UploadOutcome(false, UploadFailedMessage);
            }
        }

        private async Task<UploadOutcome> UploadToCloudAsync(AssetFileUploadDto uploadDto, CancellationToken ct)
        {
            var result = await _fileService.AddFilesAsync(uploadDto, ct);

            // AddFilesAsync 回傳匿名物件：{ success, message, data = [...] }
            var json = JsonSerializer.SerializeToElement(result);
            var success = json.TryGetProperty("success", out var s) && s.ValueKind == JsonValueKind.True;
            var message = json.TryGetProperty("message", out var m) ? m.GetString() : null;

            if (!success)
                return new UploadOutcome(false, string.IsNullOrWhiteSpace(message) ? UploadFailedMessage : message);

            var ids = json.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.Array
                ? d.EnumerateArray().Select(f => f.GetProperty("FileId").GetInt32()).ToList()
                : new List<int>();
            if (ids.Count == 0)
                return new UploadOutcome(false, UploadFailedMessage);

            var failed = uploadDto.Meta.Count - ids.Count;
            return new UploadOutcome(true, $"成功上傳 {ids.Count} 個檔案" + (failed > 0 ? $"，另有 {failed} 個失敗" : ""), ids);
        }

        private async Task<UploadOutcome> UploadToLocalAsync(AssetFileUploadDto uploadDto, string moduleId, string progId, CancellationToken ct)
        {
            var uploadsRoot = Path.GetFullPath(Path.Combine(_env.WebRootPath, "uploads"));
            var targetDir = Path.GetFullPath(Path.Combine(uploadsRoot, moduleId, progId));

            // 代號已檢查過；這裡再確認一次路徑真的在上傳資料夾底下
            if (!targetDir.StartsWith(uploadsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return new UploadOutcome(false, "模組或程式代號不正確");

            Directory.CreateDirectory(targetDir);

            var ids = new List<int>();
            foreach (var meta in uploadDto.Meta)
            {
                var ext = AssetUploadRules.GetExtension(meta.File.FileName);
                var fileName = $"{Guid.NewGuid():N}.{ext}";
                var filePath = Path.Combine(targetDir, fileName);

                try
                {
                    await using (var stream = new FileStream(filePath, FileMode.CreateNew))
                        await meta.File.CopyToAsync(stream, ct);

                    ids.Add(await _fileService.AddLocalFileAsync(uploadDto, meta, $"/uploads/{moduleId}/{progId}/{fileName}", ct));
                }
                catch
                {
                    // 資料庫沒寫成功就不留下檔案
                    try { if (System.IO.File.Exists(filePath)) System.IO.File.Delete(filePath); } catch { /* 清理失敗不影響原本的錯誤 */ }
                    throw;
                }
            }

            return new UploadOutcome(true, $"成功上傳 {ids.Count} 個檔案", ids);
        }
    }
}
