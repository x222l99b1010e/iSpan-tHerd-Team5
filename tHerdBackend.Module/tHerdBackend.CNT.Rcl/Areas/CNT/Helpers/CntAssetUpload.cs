using System.Text.Json;
using Microsoft.AspNetCore.Http;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.SYS;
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
	/// 為什麼要登錄 SYS_AssetFile：SYS 圖片管理的清單與軟刪除都以這張表為準，
	/// 直接丟 Cloudinary 而不登錄，檔案就不會出現在圖片管理裡，也沒辦法停用或管理。
	/// 上傳後的檔案會出現在 SYS 圖片管理的「CNT / {progId}」資料夾。
	///
	/// 上傳前先在這裡檢查：副檔名白名單、檔案類型要和副檔名同一類、大小上限（同 SYS 的規則）、
	/// 檔案開頭的位元組要真的是該格式（只改副檔名的檔案進不來）。
	/// </summary>
	public static class CntAssetUpload
	{
		private const string ModuleId = "CNT";

		public static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
		public static readonly string[] VideoExtensions = { ".mp4", ".webm", ".ogg" };

		public static bool HasExtension(IFormFile file, string[] allowed)
			=> allowed.Contains(Path.GetExtension(file.FileName).ToLowerInvariant());

		/// <summary>
		/// 上傳前的檢查：副檔名、類型、大小、檔案開頭的位元組。回傳錯誤訊息；沒問題回 null。
		/// </summary>
		public static async Task<string?> CheckAsync(IFormFile file, string[] allowedExtensions, string extensionError, CancellationToken ct = default)
		{
			if (file == null || file.Length == 0)
				return "沒有收到檔案";

			if (!HasExtension(file, allowedExtensions))
				return extensionError;

			var rule = AssetUploadRules.CheckFile(file.FileName, file.ContentType, file.Length);
			if (rule != null)
				return rule;

			var head = new byte[16];
			int read;
			await using (var stream = file.OpenReadStream())
				read = await stream.ReadAsync(head.AsMemory(0, head.Length), ct);

			return LooksLike(Path.GetExtension(file.FileName).ToLowerInvariant(), head, read)
				? null
				: "檔案內容和副檔名不符，請確認檔案沒有損壞";
		}

		// 依副檔名比對檔案開頭的特徵位元組
		private static bool LooksLike(string ext, byte[] h, int n)
		{
			static bool Starts(byte[] h, int n, params byte[] sig)
				=> n >= sig.Length && h.Take(sig.Length).SequenceEqual(sig);

			switch (ext)
			{
				case ".jpg":
				case ".jpeg":
					return Starts(h, n, 0xFF, 0xD8, 0xFF);
				case ".png":
					return Starts(h, n, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A);
				case ".gif":
					return Starts(h, n, (byte)'G', (byte)'I', (byte)'F', (byte)'8');
				case ".webp":
					return n >= 12 && Starts(h, n, (byte)'R', (byte)'I', (byte)'F', (byte)'F')
						&& h[8] == (byte)'W' && h[9] == (byte)'E' && h[10] == (byte)'B' && h[11] == (byte)'P';
				case ".mp4":
					return n >= 12 && h[4] == (byte)'f' && h[5] == (byte)'t' && h[6] == (byte)'y' && h[7] == (byte)'p';
				case ".webm":
					return Starts(h, n, 0x1A, 0x45, 0xDF, 0xA3);
				case ".ogg":
					return Starts(h, n, (byte)'O', (byte)'g', (byte)'g', (byte)'S');
				default:
					return false;
			}
		}

		/// <summary>上傳單一檔案，成功回傳雲端網址（https），失敗回傳 null。呼叫前請先用 <see cref="CheckAsync"/> 檢查。</summary>
		public static async Task<string?> UploadAsync(ISysAssetFileService files, IFormFile file, string progId, CancellationToken ct = default)
		{
			var dto = new AssetFileUploadDto
			{
				ModuleId = ModuleId,
				ProgId = progId,
				IsExternal = true,
				Meta = new List<AssetFileDetailsDto>
				{
					new() { File = file, AltText = ShortAlt(file.FileName), IsActive = true }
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

		// 替代文字欄位有長度上限，檔名太長就截短
		private static string ShortAlt(string fileName)
		{
			var name = Path.GetFileNameWithoutExtension(fileName);
			return name.Length <= AssetUploadRules.MaxAltTextLength ? name : name[..AssetUploadRules.MaxAltTextLength];
		}
	}
}
