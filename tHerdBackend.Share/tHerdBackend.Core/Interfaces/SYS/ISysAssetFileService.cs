using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.SYS
{
	/// <summary>圖庫的檔案與資料夾</summary>
	public interface ISysAssetFileService
	{
		Task<(int Total, int Filtered, List<AssetRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(AssetFilter filter, ListQuery list, CancellationToken ct = default);

		/// <summary>某個模組、程式資料夾裡啟用中的圖片，新的在前（選擇圖片視窗用）</summary>
		Task<PagedResult<SysAssetFileDto>> GetPickPageAsync(AssetPickQuery query, CancellationToken ct = default);

		Task<SysAssetFileDto?> GetFileById(int id, CancellationToken ct = default);
		Task<AssetFormDto?> GetFormAsync(int id, CancellationToken ct = default);
		Task<string> SaveAsync(AssetEditDto form, CancellationToken ct = default);
		Task<AssetUploadResult> UploadAsync(AssetFileUploadDto upload, CancellationToken ct = default);
		Task<string> SetActiveAsync(IReadOnlyCollection<int> ids, bool isActive, CancellationToken ct = default);
		Task<string> MoveAsync(IReadOnlyCollection<int> ids, int folderId, CancellationToken ct = default);
		Task<string> DeleteAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

		/// <summary>從回收桶放回原本的資料夾並啟用；folderId 給資料夾已經不在的檔案用</summary>
		Task<string> RestoreAsync(IReadOnlyCollection<int> ids, int? folderId, CancellationToken ct = default);

		Task<List<AssetFolderDto>> GetFoldersAsync(CancellationToken ct = default);
		Task<FolderFormDto?> GetFolderFormAsync(int? id, int? parentId, CancellationToken ct = default);
		Task<(string Message, List<FieldError> Errors)> SaveFolderAsync(FolderEditDto form, CancellationToken ct = default);
		Task<string> DeleteFolderAsync(int id, CancellationToken ct = default);
	}
}
