using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;

namespace tHerdBackend.Core.DTOs.SYS
{
	/// <summary>
	/// 上傳檔案的規則。上傳視窗能選的類型、大小提示與後端檢查都用這一份。
	/// 不收 svg、html、js 這類可以在網站上執行的格式
	/// </summary>
	public static class AssetUploadRules
	{
		private const long MegaByte = 1024 * 1024;

		public const int MaxFilesPerRequest = 20;
		public const long MaxBatchBytes = 100 * MegaByte;
		/// <summary>整個請求的上限：檔案之外再留一點給其他欄位</summary>
		public const long MaxRequestBytes = MaxBatchBytes + MegaByte;
		public const int MaxAltTextLength = 300;
		public const int MaxCaptionLength = 500;

		/// <summary>一種可以上傳的檔案。檔案開頭的內容要符合 Matches，只改副檔名的檔案進不來</summary>
		public sealed record FileType(string MimeType, long MaxBytes, Func<byte[], bool> Matches)
		{
			public bool IsImage => MimeType.StartsWith("image/");
			public long MaxMegaBytes => MaxBytes / MegaByte;
		}

		/// <summary>副檔名（小寫、不含點）與檔案類型</summary>
		public static readonly IReadOnlyDictionary<string, FileType> Types = new Dictionary<string, FileType>
		{
			["jpg"] = Image("image/jpeg", IsJpeg),
			["jpeg"] = Image("image/jpeg", IsJpeg),
			["png"] = Image("image/png", head => At(head, 0, "\u0089PNG")),
			["gif"] = Image("image/gif", head => At(head, 0, "GIF8")),
			["webp"] = Image("image/webp", head => At(head, 0, "RIFF") && At(head, 8, "WEBP")),
			["bmp"] = Image("image/bmp", head => At(head, 0, "BM")),
			["avif"] = Image("image/avif", head => At(head, 4, "ftypavi") || At(head, 4, "ftypmif1")),
			["mp4"] = Video("video/mp4", IsMp4),
			["m4v"] = Video("video/mp4", IsMp4),
			["mov"] = Video("video/quicktime", head => IsMp4(head) || At(head, 4, "moov") || At(head, 4, "mdat") || At(head, 4, "wide")),
			["webm"] = Video("video/webm", head => At(head, 0, "\u001A\u0045\u00DF\u00A3")),
			["pdf"] = new("application/pdf", 20 * MegaByte, head => At(head, 0, "%PDF"))
		};

		/// <summary>給會員看的圖片格式說明，和 <see cref="Types"/> 的圖片一致</summary>
		public const string ImageFormats = "JPG、PNG、GIF、WebP、BMP 或 AVIF";

		private const int HeadLength = 12;

		private static readonly Regex SegmentPattern = new("^[A-Za-z0-9_-]{1,50}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

		private static FileType Image(string mimeType, Func<byte[], bool> matches) => new(mimeType, 20 * MegaByte, matches);
		private static FileType Video(string mimeType, Func<byte[], bool> matches) => new(mimeType, 100 * MegaByte, matches);

		private static bool IsJpeg(byte[] head) => At(head, 0, "\u00FF\u00D8\u00FF");
		private static bool IsMp4(byte[] head) => At(head, 4, "ftyp");

		private static bool At(byte[] head, int start, string signature)
			=> head.Length >= start + signature.Length && !signature.Where((c, i) => head[start + i] != c).Any();

		/// <summary>模組、程式代號會變成資料夾名稱與雲端路徑，不能有 ..、/、\ 這類字元</summary>
		public static bool IsValidSegment(string? value) => value != null && SegmentPattern.IsMatch(value);

		/// <summary>取出小寫、不含點的副檔名；沒有副檔名回空字串</summary>
		public static string GetExtension(string? fileName) => Path.GetExtension(fileName ?? "").TrimStart('.').ToLowerInvariant();

		/// <summary>檢查一批檔案的數量與總大小，回傳錯誤訊息；沒問題回 null</summary>
		public static string? CheckBatch(IReadOnlyCollection<IFormFile> files)
		{
			if (files.Count == 0) return "請至少選擇一個檔案";
			if (files.Count > MaxFilesPerRequest) return $"一次最多上傳 {MaxFilesPerRequest} 個檔案";
			return files.Sum(file => file.Length) > MaxBatchBytes ? $"一次上傳的檔案加起來最多 {MaxBatchBytes / MegaByte} MB，請分批上傳" : null;
		}

		/// <summary>檢查單一檔案的類型、大小與內容，回傳錯誤訊息；沒問題回 null</summary>
		public static async Task<string?> CheckFileAsync(IFormFile file, CancellationToken ct = default)
		{
			var name = Path.GetFileName(file.FileName);
			if (name.Length > 40) name = name[..40] + "…";

			if (!Types.TryGetValue(GetExtension(file.FileName), out var type))
				return $"「{name}」不是可以上傳的類型，可上傳：{string.Join('、', Types.Keys)}";
			if (file.Length == 0) return $"「{name}」是空的檔案";
			if (file.Length > type.MaxBytes) return $"「{name}」超過 {type.MaxMegaBytes} MB";

			var head = new byte[Math.Min(HeadLength, file.Length)];
			await using var stream = file.OpenReadStream();
			await stream.ReadExactlyAsync(head, ct);
			return type.Matches(head) ? null : $"「{name}」的內容和副檔名不符，請確認檔案沒有損壞";
		}
	}
}
