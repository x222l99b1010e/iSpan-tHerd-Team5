using tHerdBackend.Core.DTOs;

namespace tHerdBackend.Core.Interfaces.SYS
{
	/// <summary>檔案的上傳與刪除（圖庫的查詢與維護在 <see cref="ISysAssetFileService"/>）</summary>
	public interface ISysAssetFileRepository
	{
		/// <summary>存檔案並登記到圖庫。單一檔案失敗不影響其他檔案，失敗的檔名列在結果裡</summary>
		Task<AssetUploadResult> AddFilesAsync(AssetFileUploadDto upload, CancellationToken ct = default);

		/// <summary>標記為已刪除，不會刪掉雲端或主機上的檔案</summary>
		Task DeleteImage(int fileId, CancellationToken ct = default);
	}
}
