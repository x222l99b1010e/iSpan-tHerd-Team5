namespace tHerdBackend.Core.DTOs.CNT
{
	/// <summary>文章狀態與固定分類（CNT_Page.Status 存字串）</summary>
	public static class ArticleCodes
	{
		public const string Draft = "0";
		public const string Published = "1";
		public const string Archived = "2";
		public const string Trashed = "9";

		/// <summary>CNT_PageType 的「首頁」：至少要留一篇，也不能和一般文章互換分類</summary>
		public const int HomeTypeId = 1000;

		public static readonly IReadOnlyList<(string Value, string Text)> EditableStatuses =
			[(Draft, "草稿"), (Published, "已發布"), (Archived, "已下架")];

		public static string StatusText(string? status) => status switch
		{
			Draft => "草稿",
			Published => "已發布",
			Archived => "已下架",
			Trashed => "在回收桶",
			_ => "未知"
		};
	}

	/// <summary>文章排程的動作與執行狀態（CNT_Schedule 存字串）</summary>
	public static class ScheduleCodes
	{
		public const string Publish = "1";
		public const string Unpublish = "2";

		public const string Pending = "0";
		public const string Running = "1";
		public const string Done = "2";
		public const string Failed = "9";

		public static readonly IReadOnlyList<(string Value, string Text)> Actions = [(Publish, "發布"), (Unpublish, "下架")];

		public static string ActionText(string? action) => Actions.FirstOrDefault(a => a.Value == action).Text ?? "不支援的動作";

		public static string StatusText(string? status) => status switch
		{
			Pending => "待執行",
			Running => "執行中",
			Done => "已完成",
			_ => "失敗"
		};
	}

	/// <summary>後台可以新增的內容區塊（CNT_PageBlock.BlockType）。前台文章頁只會顯示這三種</summary>
	public static class BlockCodes
	{
		public const string RichText = "richtext";
		public const string Image = "image";
		public const string Link = "cta";

		public static string Text(string? type) => type switch
		{
			RichText => "文字",
			Image => "圖片",
			Link => "按鈕連結",
			_ => "前台不支援的類型"
		};
	}
}
