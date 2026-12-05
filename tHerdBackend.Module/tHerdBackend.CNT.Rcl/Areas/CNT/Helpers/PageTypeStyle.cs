namespace tHerdBackend.CNT.Rcl.Helpers
{
	/// <summary>
	/// 文章分類的 badge 顏色與圖示（列表、詳細、刪除頁共用同一套）。
	/// 每個分類固定一個顏色，顏色定義在後台共用樣式 admin-common.css 的 badge-cat-*，
	/// 刻意避開狀態用色（綠＝已發佈、灰＝草稿、黃＝封存、紅＝刪除、藍＝進行中），
	/// 同一列的分類與狀態不會被看成同一類資訊。新增分類時在這裡補上一行即可。
	/// </summary>
	public static class PageTypeStyle
	{
		private static readonly Dictionary<string, (string Badge, string Icon)> Styles = new()
		{
			["首頁"] = ("badge-cat-indigo", "fa-house"),
			["極受歡迎"] = ("badge-cat-orange", "fa-fire"),
			["健身"] = ("badge-cat-teal", "fa-dumbbell"),
			["營養"] = ("badge-cat-brown", "fa-apple-whole"),
			["美容美妝"] = ("badge-cat-pink", "fa-wand-magic-sparkles"),
			["文章"] = ("badge-cat-slate", "fa-newspaper"),
			["影片"] = ("badge-cat-cyan", "fa-circle-play"),
			["健康專家"] = ("badge-cat-fuchsia", "fa-user-doctor"),
		};

		public static string BadgeClass(string? typeName)
			=> typeName != null && Styles.TryGetValue(typeName, out var s) ? s.Badge : "bg-secondary";

		public static string Icon(string? typeName)
			=> typeName != null && Styles.TryGetValue(typeName, out var s) ? s.Icon : "fa-file-lines";
	}
}
