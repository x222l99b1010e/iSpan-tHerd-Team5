using Microsoft.EntityFrameworkCore;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.Common.SYS
{
	/// <summary>表單存檔時檢查選到的圖片</summary>
	public static class AssetImages
	{
		public const string NotImage = "這個檔案不是圖片，或已經從系統檔案刪除，請換一張";

		public static Task<bool> IsImageAsync(this IQueryable<SysAssetFile> files, int fileId, CancellationToken ct)
			=> files.AnyAsync(f => f.FileId == fileId && !f.IsDeleted && f.MimeType.StartsWith("image/"), ct);
	}
}
