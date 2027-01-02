using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.Common.SYS
{
	/// <summary>欄位與文字內容用到圖庫圖片時的檢查</summary>
	public static class AssetImages
	{
		public const string NotImage = "這張圖片前台顯示不出來（不是圖片、已經刪除，或只放在這台主機），請換一張";

		// HtmlWhitelist 過濾過的標籤，屬性一律用雙引號，裡面的 " 與 > 都編碼過
		private static readonly Regex ImageTag = new("<img\\b[^>]*?\\ssrc=\"([^\"]*)\"[^>]*>", RegexOptions.NonBacktracking);

		/// <summary>
		/// 前台顯示得出來的圖片：有網址，而且不是只放在後台主機上的檔案（/uploads/ 開頭，前台讀不到）
		/// </summary>
		public static IQueryable<SysAssetFile> ShowableImages(this IQueryable<SysAssetFile> files)
			=> files.Where(f => !f.IsDeleted && f.MimeType.StartsWith("image/")
				&& f.FileUrl != null && f.FileUrl != "" && !f.FileUrl.StartsWith("/uploads/"));

		/// <summary>表單存檔時檢查選到的是不是前台顯示得出來的圖片</summary>
		public static Task<bool> IsImageAsync(this IQueryable<SysAssetFile> files, int fileId, CancellationToken ct)
			=> files.ShowableImages().AnyAsync(f => f.FileId == fileId, ct);

		/// <summary>文字裡的圖片網址。放進文字的圖片只留下網址，沒有檔案編號；html 要先用 HtmlWhitelist 過濾過</summary>
		public static IEnumerable<string> UrlsIn(string html) => ImageTag.Matches(html).Select(UrlOf);

		/// <summary>這幾段文字用到、但已經停用或刪除的圖片網址，前台不顯示。不是圖庫的圖片不管</summary>
		public static async Task<HashSet<string>> HiddenInAsync(this IQueryable<SysAssetFile> files, IEnumerable<string> htmls, CancellationToken ct)
		{
			var urls = htmls.SelectMany(UrlsIn).Distinct().ToList();
			if (urls.Count == 0) return [];

			// 同一個網址可能登記過兩次，還有一筆能用就照樣顯示
			var found = await files.Where(f => urls.Contains(f.FileUrl)).Select(f => new { f.FileUrl, IsShown = f.IsActive && !f.IsDeleted }).ToListAsync(ct);
			return found.GroupBy(f => f.FileUrl, StringComparer.OrdinalIgnoreCase)
				.Where(same => !same.Any(f => f.IsShown)).Select(same => same.Key)
				.ToHashSet(StringComparer.OrdinalIgnoreCase);
		}

		/// <summary>從文字裡拿掉這些網址的圖片</summary>
		public static string Without(string html, HashSet<string> urls)
			=> urls.Count == 0 ? html : ImageTag.Replace(html, tag => urls.Contains(UrlOf(tag)) ? "" : tag.Value);

		private static string UrlOf(Match tag) => WebUtility.HtmlDecode(tag.Groups[1].Value);
	}
}
