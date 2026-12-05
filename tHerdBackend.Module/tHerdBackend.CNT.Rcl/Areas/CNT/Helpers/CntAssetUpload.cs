using System.Text.Json;
using Microsoft.AspNetCore.Http;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.Interfaces.SYS;

namespace tHerdBackend.CNT.Rcl.Helpers
{
	/// <summary>
	/// 內容模組的圖片／影片上傳：一律上傳到雲端（Cloudinary），並登錄到「SYS 圖片管理」（SYS_AssetFile）。
	///
	/// 為什麼不存本機：
	/// 1. uploads/ 在 .gitignore 裡，檔案只存在「上傳的那台電腦」，組員、前台 API、部署環境都拿不到 → 破圖。
	/// 2. TinyMCE 會把同網域的圖片網址改成相對路徑（../../uploads/...），換一個頁面或從前台顯示就對不到。
	///
	/// 為什麼要登錄 SYS_AssetFile：SYS「Cloudinary 清理」會刪除資料庫沒有紀錄的雲端檔案，
	/// 直接丟 Cloudinary 而不登錄，之後會被當成孤兒檔清掉。
	/// 上傳後的檔案會出現在 SYS 圖片管理的「CNT / {progId}」資料夾。
	/// </summary>
	public static class CntAssetUpload
	{
		private const string ModuleId = "CNT";

		public static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
		public static readonly string[] VideoExtensions = { ".mp4", ".webm", ".ogg" };

		public static bool HasExtension(IFormFile file, string[] allowed)
			=> allowed.Contains(Path.GetExtension(file.FileName).ToLowerInvariant());

		/// <summary>上傳單一檔案，成功回傳雲端網址（https），失敗回傳 null。</summary>
		public static async Task<string?> UploadAsync(ISysAssetFileService files, IFormFile file, string progId, CancellationToken ct = default)
		{
			var dto = new AssetFileUploadDto
			{
				ModuleId = ModuleId,
				ProgId = progId,
				IsExternal = true,
				Meta = new List<AssetFileDetailsDto>
				{
					new() { File = file, AltText = Path.GetFileNameWithoutExtension(file.FileName), IsActive = true }
				}
			};

			// AddFilesAsync 回傳匿名物件：{ success, message, data = [ { FileUrl, ... } ] }
			var result = await files.AddFilesAsync(dto, ct);
			using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result));
			var root = doc.RootElement;

			if (!root.TryGetProperty("success", out var ok) || ok.ValueKind != JsonValueKind.True) return null;
			if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array || data.GetArrayLength() == 0) return null;
			if (!data[0].TryGetProperty("FileUrl", out var url)) return null;

			var location = url.GetString();
			return string.IsNullOrWhiteSpace(location) ? null : location;
		}
	}
}
