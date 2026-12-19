using System.Text.RegularExpressions;

namespace tHerdBackend.Core.DTOs.SYS
{
	/// <summary>
	/// 上傳檔案的共用檢查（共用上傳端點與資料夾建立都用這一份）：
	/// - 模組、程式代號只允許英數字、底線、連字號（會變成資料夾名稱與雲端路徑，不能有 ..、/、\）。
	/// - 副檔名白名單，且檔案類型要和副檔名同一類；不收 svg、html、js 等可在網站上執行的格式。
	/// - 大小上限依類型，一次最多 <see cref="MaxFilesPerRequest"/> 個檔案。
	/// </summary>
	public static class AssetUploadRules
	{
		public const int MaxSegmentLength = 50;
		public const int MaxFileNameLength = 200;
		public const int MaxFilesPerRequest = 20;
		public const int MaxAltTextLength = 600;   // SYS_AssetFile.AltText
		public const int MaxCaptionLength = 1000;  // SYS_AssetFile.Caption

		public const long MaxImageBytes = 20L * 1024 * 1024;
		public const long MaxVideoBytes = 100L * 1024 * 1024;
		public const long MaxDocBytes = 20L * 1024 * 1024;

		private static readonly Regex SegmentPattern = new(
			@"^[A-Za-z0-9_-]{1,50}$",
			RegexOptions.Compiled | RegexOptions.CultureInvariant,
			TimeSpan.FromSeconds(1));

		private static readonly HashSet<string> ImageExt = new(StringComparer.OrdinalIgnoreCase)
			{ "jpg", "jpeg", "png", "gif", "webp", "bmp", "avif" };

		private static readonly HashSet<string> VideoExt = new(StringComparer.OrdinalIgnoreCase)
			{ "mp4", "webm", "mov", "m4v" };

		private static readonly HashSet<string> DocExt = new(StringComparer.OrdinalIgnoreCase)
			{ "pdf", "zip", "txt", "log", "csv" };

		public static bool IsValidSegment(string? value)
			=> !string.IsNullOrEmpty(value) && SegmentPattern.IsMatch(value);

		/// <summary>檢查模組與程式代號，回傳錯誤訊息；沒問題回 null。</summary>
		public static string? CheckSegments(string? moduleId, string? progId)
		{
			if (!IsValidSegment(moduleId) || !IsValidSegment(progId))
				return "模組或程式代號不正確（只能使用英數字、底線、連字號，最多 50 字）";
			return null;
		}

		/// <summary>取出小寫、不含點的副檔名；沒有副檔名回空字串。</summary>
		public static string GetExtension(string? fileName)
			=> Path.GetExtension(fileName ?? "").TrimStart('.').ToLowerInvariant();

		/// <summary>檢查單一檔案，回傳錯誤訊息；沒問題回 null。</summary>
		public static string? CheckFile(string? fileName, string? contentType, long length)
		{
			var name = Path.GetFileName(fileName ?? "");
			if (string.IsNullOrWhiteSpace(name))
				return "檔名不可空白";
			if (name.Length > MaxFileNameLength)
				return $"檔名最多 {MaxFileNameLength} 字";
			if (length <= 0)
				return $"檔案「{Shorten(name)}」是空的";

			var ext = GetExtension(name);
			var type = (contentType ?? "").Trim();

			if (ImageExt.Contains(ext))
			{
				if (!type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
					return $"檔案「{Shorten(name)}」的類型和副檔名不一致";
				if (length > MaxImageBytes)
					return $"圖片「{Shorten(name)}」超過 {MaxImageBytes / 1024 / 1024} MB";
				return null;
			}

			if (VideoExt.Contains(ext))
			{
				if (!type.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
					return $"檔案「{Shorten(name)}」的類型和副檔名不一致";
				if (length > MaxVideoBytes)
					return $"影片「{Shorten(name)}」超過 {MaxVideoBytes / 1024 / 1024} MB";
				return null;
			}

			if (DocExt.Contains(ext))
			{
				if (type.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) ||
					type.Contains("javascript", StringComparison.OrdinalIgnoreCase) ||
					type.Contains("svg", StringComparison.OrdinalIgnoreCase))
					return $"檔案「{Shorten(name)}」的類型和副檔名不一致";
				if (length > MaxDocBytes)
					return $"檔案「{Shorten(name)}」超過 {MaxDocBytes / 1024 / 1024} MB";
				return null;
			}

			return string.IsNullOrEmpty(ext)
				? $"檔案「{Shorten(name)}」沒有副檔名"
				: $"不支援的檔案類型 .{ext}（可上傳：圖片、影片、pdf、zip、txt、log、csv）";
		}

		/// <summary>檢查替代文字與說明的長度（欄位上限），回傳錯誤訊息；沒問題回 null。</summary>
		public static string? CheckMeta(string? altText, string? caption)
		{
			if (altText != null && altText.Length > MaxAltTextLength)
				return $"替代文字最多 {MaxAltTextLength} 字";
			if (caption != null && caption.Length > MaxCaptionLength)
				return $"說明最多 {MaxCaptionLength} 字";
			return null;
		}

		private static string Shorten(string name)
			=> name.Length <= 40 ? name : name[..40] + "…";
	}
}
