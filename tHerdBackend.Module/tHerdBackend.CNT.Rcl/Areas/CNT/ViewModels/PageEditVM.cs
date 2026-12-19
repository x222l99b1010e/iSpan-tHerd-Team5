using tHerdBackend.CNT.Rcl.Areas.CNT.Attributes;
using tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels.Enums;
using tHerdBackend.Infra.Models;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels
{
	public class PageEditVM
	{
		public int PageId { get; set; }           // 文章 ID

		[Required(ErrorMessage = "標題必填")]
		[StringLength(255, ErrorMessage = "標題最多 255 字")]
		public string Title { get; set; }         // 標題

		[Required(ErrorMessage = "狀態必填")]
		[EnumDataType(typeof(PageStatus))]
		public PageStatus Status { get; set; }    // 改成 enum，而不是 string

		public DateTime? RevisedDate { get; set; } // 異動時間

		// 下拉選單使用（不驗證）
		[ValidateNever]
		public IEnumerable<SelectListItem> StatusList { get; set; }

		// ⭐ 使用者選取的標籤 Id（多選）
		[Required(ErrorMessage = "標籤必填")]
		public List<int> SelectedTagIds { get; set; } = new();

		// ⭐ 可供選擇的標籤清單（只做 UI 選項，不驗證）
		[ValidateNever]
		public IEnumerable<SelectListItem> TagOptions { get; set; }


		// ⭐ 區塊列表 ⭐ 預設給一個空集合
		public List<CntPageBlock> Blocks { get; set; } = new();

		// PageEditVM.cs
		public int PageTypeId { get; set; }
		public bool IsHomePage => PageTypeId == 1000;
		// 類型顯示用
		public string PageTypeName { get; set; } = string.Empty;


		// ✅ 新增：是否設定排程
		public bool HasSchedule { get; set; } = false;

		// 排程欄位
		[Display(Name = "排程時間")]
		[RequiredIf("HasSchedule", "排程時間必填")]
		public DateTime? ScheduledDate { get; set; }

		[Display(Name = "排程動作")]
		public ActionType? ActionType { get; set; }

		// 狀態中文顯示
		public string StatusText =>
			Status switch
			{
				PageStatus.Draft => "草稿",
				PageStatus.Published => "已發佈",
				PageStatus.Archived => "封存",
				PageStatus.Deleted => "刪除",
				_ => "未知"
			};

		// 狀態對應的 Badge 樣式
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
