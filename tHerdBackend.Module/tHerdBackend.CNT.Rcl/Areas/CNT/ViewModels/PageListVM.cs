using System;
using System.Collections.Generic;
using tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels.Enums;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels
{
	public class PageListVM
	{
		public int PageId { get; set; }
		public string Title { get; set; }
		public string PageTypeName { get; set; } // ⭐ 文章類型名稱
		public PageStatus Status { get; set; }   // 用 enum 取代 string

		public DateTime CreatedDate { get; set; }
		public DateTime? RevisedDate { get; set; }

		// 文章分類：每個分類固定一個顏色（對照表見 Helpers/PageTypeStyle.cs）
		public string PageTypeBadgeClass => tHerdBackend.CNT.Rcl.Helpers.PageTypeStyle.BadgeClass(PageTypeName);

		// ⭐ 狀態：顏色樣式
		public string StatusBadgeClass =>
			Status switch
			{
				PageStatus.Draft => "bg-secondary text-white",
				PageStatus.Published => "bg-success text-white",
				PageStatus.Archived => "bg-warning text-white",
				PageStatus.Deleted => "bg-danger text-white",
				_ => "bg-dark text-white"
			};


		// 文章分類：圖示（Font Awesome，對照表見 Helpers/PageTypeStyle.cs）
		public string PageTypeIcon => tHerdBackend.CNT.Rcl.Helpers.PageTypeStyle.Icon(PageTypeName);

		// 狀態：文字
		public string StatusText =>
			Status switch
			{
				PageStatus.Draft => "草稿",
				PageStatus.Published => "已發佈",
				PageStatus.Archived => "封存",
				PageStatus.Deleted => "刪除",
				_ => "未知"
			};
	}
}
