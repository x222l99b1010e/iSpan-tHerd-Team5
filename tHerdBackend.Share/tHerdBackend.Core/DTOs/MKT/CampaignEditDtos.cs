using System.ComponentModel.DataAnnotations;
using tHerdBackend.Core.DTOs.Common;

namespace tHerdBackend.Core.DTOs.MKT
{
	/// <summary>新增、修改活動的表單</summary>
	public class CampaignEditDto
	{
		/// <summary>0 是新增</summary>
		public int CampaignId { get; set; }

		/// <summary>打開表單時資料的最後異動時間，存檔時用來檢查有沒有被別人改過</summary>
		public long Version { get; set; }

		[Display(Name = "活動名稱")]
		[Required(ErrorMessage = "請填活動名稱")]
		[StringLength(100, ErrorMessage = "活動名稱最多 100 字")]
		public string CampaignName { get; set; } = string.Empty;

		[Display(Name = "活動描述")]
		[StringLength(500, ErrorMessage = "活動描述最多 500 字")]
		public string? CampaignDescription { get; set; }

		[Display(Name = "開始日期")]
		[Required(ErrorMessage = "請填開始日期")]
		[DataType(DataType.Date)]
		public DateTime? StartDate { get; set; }

		[Display(Name = "結束日期")]
		[DataType(DataType.Date)]
		public DateTime? EndDate { get; set; }

		[Display(Name = "啟用")]
		public bool IsActive { get; set; } = true;

		/// <summary>活動停用時才有作用，啟用中的活動不會停優惠券</summary>
		[Display(Name = "底下的優惠券一起停用")]
		public bool StopCoupons { get; set; }
	}

	/// <summary>修改表單，另外帶建檔資訊給畫面看</summary>
	public class CampaignFormDto : CampaignEditDto
	{
		public int CouponCount { get; set; }

		/// <summary>底下啟用中、還沒結束的優惠券名稱</summary>
		public List<string> OpenCoupons { get; set; } = [];

		/// <summary>會員已經領走、現在還能用的張數</summary>
		public int UsableClaimedQty { get; set; }

		public AuditInfoDto? Audit { get; set; }
	}
}
