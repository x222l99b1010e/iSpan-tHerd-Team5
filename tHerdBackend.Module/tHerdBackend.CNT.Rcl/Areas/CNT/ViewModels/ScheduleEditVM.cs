using tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels.Enums;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels
{
	public class ScheduleEditVM
	{
		public int ScheduleId { get; set; }
		public int PageId { get; set; }

		[BindNever, ValidateNever]
		public string? PageTitle { get; set; }

		[BindNever, ValidateNever]
		public string? PageTypeName { get; set; }

		[Display(Name = "文章動作")]
		[Required(ErrorMessage = "{0} 必選")]
		public ActionType ActionType { get; set; }

		[Display(Name = "預定時間")]
		[Required(ErrorMessage = "{0} 必填")]
		public DateTime ScheduledDate { get; set; }

		[BindNever, ValidateNever]
		public ScheduleStatus Status { get; set; }

		// 顯示用
		[ValidateNever]
		public string StatusText => Status.GetDisplayName();

		[ValidateNever]
		public string ActionTypeText => ActionType.GetDisplayName();

		// badge 樣式
		[ValidateNever]
		// 排程動作是類型不是狀態：一律用品牌色標籤（規範見 admin-common.css）
		public string ActionBadgeClass => "badge-tag";

		[ValidateNever]
		public string StatusBadgeClass => Status switch
		{
			ScheduleStatus.Pending => "bg-warning text-dark",
			ScheduleStatus.Processing => "bg-primary",
			ScheduleStatus.Done => "bg-success",
			ScheduleStatus.Failed => "bg-danger",
			_ => "bg-secondary"
		};
	}
}
