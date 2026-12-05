using tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels.Enums;
using tHerdBackend.Infra.Models;
using System;
using System.Collections.Generic;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels
{
	public class PageDetailVM
	{
		public int PageId { get; set; }
		public string Title { get; set; }
		public PageStatus Status { get; set; }
		public DateTime CreatedDate { get; set; }
		public DateTime? RevisedDate { get; set; }

		//頁面類型
		public int PageTypeId { get; set; }
		public string PageTypeName { get; set; } = "";  // ⭐ 類別顯示用
		public bool IsHomePage => PageTypeId == 1000;

		// ⭐ 顯示標籤名稱（不是 Id）
		public List<string> TagNames { get; set; } = new();

		// ⭐ 加上 Blocks
		public List<CntPageBlock> Blocks { get; set; } = new();

		// ⭐ 新增：排程清單
		public List<ScheduleVM> Schedules { get; set; } = new();


		// ⭐ 額外：讓 Razor 直接顯示中文狀態，不用再寫判斷
		public string StatusText =>
			Status switch
			{
				PageStatus.Draft => "草稿",
				PageStatus.Published => "已發佈",
				PageStatus.Archived => "封存",
				PageStatus.Deleted => "刪除",
				_ => "未知"
			};

		public string StatusBadgeClass =>
			Status switch
			{
				PageStatus.Draft => "bg-secondary",
				PageStatus.Published => "bg-success",
				PageStatus.Archived => "bg-warning",
				PageStatus.Deleted => "bg-danger",
				_ => "bg-dark"
			};

		// 文章分類：每個分類固定一個顏色（對照表見 Helpers/PageTypeStyle.cs）
		public string PageTypeBadgeClass => tHerdBackend.CNT.Rcl.Helpers.PageTypeStyle.BadgeClass(PageTypeName);
	}
}
