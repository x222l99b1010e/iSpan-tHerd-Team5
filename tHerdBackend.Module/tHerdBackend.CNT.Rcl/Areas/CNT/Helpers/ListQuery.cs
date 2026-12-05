using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;

namespace tHerdBackend.CNT.Rcl.Helpers
{
	/// <summary>
	/// 列表頁網址工具：以「目前網址的查詢條件」為基礎，只換掉要改的參數。
	/// 排序、分頁、篩選標籤的連結都用這裡產生，彼此就不會互相洗掉（例如換頁後排序不見）。
	/// </summary>
	public static class ListQuery
	{
		/// <summary>目前網址換掉指定參數；值是 null 或空字串代表拿掉該參數。</summary>
		public static string With(HttpContext context, params (string Key, string? Value)[] changes)
		{
			var query = new Dictionary<string, StringValues>(
				QueryHelpers.ParseQuery(context.Request.QueryString.Value),
				StringComparer.OrdinalIgnoreCase);

			foreach (var (key, value) in changes)
			{
				if (string.IsNullOrEmpty(value)) query.Remove(key);
				else query[key] = value;
			}

			return $"{context.Request.PathBase}{context.Request.Path}{QueryString.Create(query).ToUriComponent()}";
		}

		/// <summary>換頁連結（保留排序與篩選）。</summary>
		public static string Page(HttpContext context, int page)
			=> With(context, ("page", page.ToString()));

		/// <summary>
		/// 可排序的表頭：點一次升冪、再點一次降冪，換排序時回到第 1 頁。
		/// currentField / currentOrder 是目前生效的排序（含預設值）。
		/// </summary>
		public static IHtmlContent SortHeader(HttpContext context, string title, string field, string? currentField, string? currentOrder)
		{
			var active = string.Equals(field, currentField, StringComparison.OrdinalIgnoreCase);
			var asc = string.Equals(currentOrder, "asc", StringComparison.OrdinalIgnoreCase);
			var nextOrder = active && asc ? "desc" : "asc";
			var url = With(context, ("sortField", field), ("sortOrder", nextOrder), ("page", null));
			var icon = !active ? "fa-sort" : asc ? "fa-sort-up" : "fa-sort-down";

			var html = new HtmlContentBuilder();
			html.AppendHtml($"<a class=\"th-sort{(active ? " active" : "")}\" href=\"{HtmlEncoder.Default.Encode(url)}\">");
			html.Append(title);
			html.AppendHtml($"<i class=\"fa-solid {icon}\" aria-hidden=\"true\"></i></a>");
			return html;
		}
	}
}
