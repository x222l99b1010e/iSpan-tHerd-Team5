using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SYS;

namespace tHerdBackend.Services.Common.SYS
{
    /// <summary>
    /// 圖片與資料夾服務：輸入檢查（編號、長度、筆數上限）放在這一層，Repository 只管存取。
    /// 對外只回使用者看得懂的訊息。
    /// </summary>
    public class SysAssetFileService : ISysAssetFileService
    {
        public const int MaxBatchItems = 500;       // 一次批次處理的檔案或資料夾數
        public const int MaxFolderNameLength = 100; // 資料夾名稱（欄位上限 200，留餘裕）
        public const int MaxPageLength = 200;       // 資料夾列表每頁筆數
        public const int MaxKeywordLength = 100;
        public const int MaxImageSide = 20000;      // 圖片寬、高的合理上限

        private readonly ISysAssetFileRepository _frepo;

        public SysAssetFileService(ISysAssetFileRepository frepo)
        {
            _frepo = frepo;
        }

        private static object Fail(string message) => new { success = false, message };

        /// <summary>整理編號清單：去掉 0 與負數、去重複。</summary>
        private static List<int> CleanIds(IEnumerable<int>? ids)
            => (ids ?? Enumerable.Empty<int>()).Where(i => i > 0).Distinct().ToList();

        /// <summary>檢查資料夾名稱，回傳錯誤訊息；沒問題回 null，trimmed 為去空白後的名稱。</summary>
        public static string? CheckFolderName(string? name, out string trimmed)
        {
            trimmed = (name ?? "").Trim();
            if (trimmed.Length == 0) return "請輸入資料夾名稱";
            if (trimmed.Length > MaxFolderNameLength) return $"資料夾名稱最多 {MaxFolderNameLength} 字";
            if (trimmed == "." || trimmed == ".." ||
                trimmed.IndexOfAny(new[] { '/', '\\' }) >= 0 ||
                trimmed.Any(char.IsControl))
                return "資料夾名稱不可使用 / \\ 或控制字元";
            return null;
        }

        // ============================================================
        //  檔案 / 圖片：查詢、上傳、刪除、更新
        // ============================================================

        public Task<PagedResult<SysAssetFileDto>> GetPagedFilesAsync(ImageFilterQueryDto query, CancellationToken ct = default)
        {
            query ??= new ImageFilterQueryDto();
            query.PageIndex = Math.Max(1, query.PageIndex);
            query.PageSize = Math.Clamp(query.PageSize, 1, ImageFilterQueryDto.MaxPageSize);
            if (query.Keyword != null && query.Keyword.Length > MaxKeywordLength)
                query.Keyword = query.Keyword[..MaxKeywordLength];
            return _frepo.GetPagedFilesAsync(query, ct);
        }

        public Task<List<SysAssetFileDto>> GetFilesByProg(string moduleId, string progId, CancellationToken ct = default)
            => _frepo.GetFilesByProg(moduleId, progId, ct);

        public Task<SysAssetFileDto?> GetFileById(int id, CancellationToken ct = default)
            => _frepo.GetFileById(id, ct);

        public async Task AddLocalFileAsync(AssetFileUploadDto uploadDto, AssetFileDetailsDto meta, string fileUrl, CancellationToken ct = default)
            => await _frepo.AddLocalFileAsync(uploadDto, meta, fileUrl, ct);

        public Task<object> AddFilesAsync(AssetFileUploadDto uploadDto, CancellationToken ct = default)
            => _frepo.AddFilesAsync(uploadDto, ct);

        public Task<object> UpdateImageMeta(SysAssetFileDto dto, CancellationToken ct = default)
        {
            if (dto == null)
                return Task.FromResult(Fail("空的輸入資料"));
            if (dto.FileId <= 0)
                return Task.FromResult(Fail("檔案編號無效"));

            dto.AltText = dto.AltText?.Trim();
            dto.Caption = dto.Caption?.Trim();

            var metaError = AssetUploadRules.CheckMeta(dto.AltText, dto.Caption);
            if (metaError != null)
                return Task.FromResult(Fail(metaError));

            if (dto.Width is < 0 or > MaxImageSide || dto.Height is < 0 or > MaxImageSide)
                return Task.FromResult(Fail($"寬、高需介於 0 到 {MaxImageSide}"));

            return _frepo.UpdateImageMeta(dto, ct);
        }

        /// <summary>即時更新單一欄位（AltText、Caption）。不合法時丟出 <see cref="UserFacingException"/>。</summary>
        public async Task<bool> UpdateFileMetaField(FileMetaUpdateDto model)
        {
            if (model == null || model.FileId <= 0)
                throw new UserFacingException("檔案編號無效");

            var field = (model.Field ?? "").Trim().ToLowerInvariant();
            if (field != "alttext" && field != "caption")
                throw new UserFacingException("不允許修改這個欄位");

            var value = model.Value?.Trim();
            var metaError = field == "alttext"
                ? AssetUploadRules.CheckMeta(value, null)
                : AssetUploadRules.CheckMeta(null, value);
            if (metaError != null)
                throw new UserFacingException(metaError);

            model.Field = field;
            model.Value = value;
            return await _frepo.UpdateFileMetaField(model);
        }

        public Task<object> DeleteImage(int fileId, CancellationToken ct = default)
        {
            if (fileId <= 0)
                return Task.FromResult(Fail("檔案編號無效"));
            return _frepo.DeleteImage(fileId, ct);
        }

        public Task<object> BatchDelete(List<int> ids, CancellationToken ct = default)
        {
            var clean = CleanIds(ids);
            if (clean.Count == 0)
                return Task.FromResult(Fail("未選取任何項目"));
            if (clean.Count > MaxBatchItems)
                return Task.FromResult(Fail($"一次最多處理 {MaxBatchItems} 個項目"));
            return _frepo.BatchDelete(clean, ct);
        }

        public Task<object> BatchSetActive(BatchActiveRequest req)
        {
            var clean = CleanIds(req?.Ids);
            if (clean.Count == 0)
                return Task.FromResult(Fail("未選取任何項目"));
            if (clean.Count > MaxBatchItems)
                return Task.FromResult(Fail($"一次最多處理 {MaxBatchItems} 個項目"));
            return _frepo.BatchSetActive(new BatchActiveRequest { Ids = clean, IsActive = req!.IsActive });
        }

        // ============================================================
        //  資料夾：CRUD、移動、結構
        // ============================================================

        public Task<object> CreateFolderAsync(string folderName, int? parentId)
        {
            var error = CheckFolderName(folderName, out var name);
            if (error != null)
                return Task.FromResult(Fail(error));
            if (parentId == 0) parentId = null;
            return _frepo.CreateFolderAsync(name, parentId);
        }

        public Task<object> RenameFolder(SysFolderDto dto)
        {
            if (dto == null || dto.FolderId <= 0)
                return Task.FromResult(Fail("資料夾編號無效"));

            var error = CheckFolderName(dto.FolderName, out var name);
            if (error != null)
                return Task.FromResult(Fail(error));

            dto.FolderName = name;
            return _frepo.RenameFolder(dto);
        }

        public Task<object> DeleteFolder(int folderId)
        {
            if (folderId <= 0)
                return Task.FromResult(Fail("資料夾編號無效"));
            return _frepo.DeleteFolder(folderId);
        }

        public Task<object> GetTreeData()
            => _frepo.GetTreeData();

        public Task<object> GetAllFolders()
            => _frepo.GetAllFolders();

        public Task<object> MoveToFolder(MoveRequestDto dto)
        {
            var fileIds = CleanIds(dto?.FileIds);
            var folderIds = CleanIds(dto?.FolderIds);

            if (fileIds.Count + folderIds.Count == 0)
                return Task.FromResult(Fail("沒有選取項目"));
            if (fileIds.Count + folderIds.Count > MaxBatchItems)
                return Task.FromResult(Fail($"一次最多處理 {MaxBatchItems} 個項目"));

            return _frepo.MoveToFolder(new MoveRequestDto
            {
                FileIds = fileIds,
                FolderIds = folderIds,
                FolderId = dto!.FolderId is null or 0 ? null : dto.FolderId
            });
        }

        // ============================================================
        //  檔案總管用查詢 (資料夾 + 檔案 + 麵包屑)
        // ============================================================

        public Task<object> GetPagedFolderItems(
            int? parentId = null,
            string? keyword = "",
            int? start = null,
            int? length = null,
            int draw = 1,
            string? orderColumn = "Name",
            string? orderDir = "asc")
        {
            if (parentId is null or <= 0) parentId = null;

            keyword = keyword?.Trim();
            if (keyword != null && keyword.Length > MaxKeywordLength)
                keyword = keyword[..MaxKeywordLength];

            // 有帶分頁參數時一律限制每頁筆數；沒帶時（一般模式）交給 Repository 套預設上限
            if (length.HasValue)
                length = Math.Clamp(length.Value, 1, MaxPageLength);
            if (start.HasValue)
                start = Math.Max(0, start.Value);

            return _frepo.GetPagedFolderItems(parentId, keyword, start, length, draw, orderColumn, orderDir);
        }

        public Task<object> GetBreadcrumbPath(int folderId)
            => _frepo.GetBreadcrumbPath(folderId);
    }
}
