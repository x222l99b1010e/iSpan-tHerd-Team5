using System.ComponentModel.DataAnnotations;
using tHerdBackend.Core.DTOs.Common;

namespace tHerdBackend.Core.DTOs.MKT
{
	/// <summary>新增、修改優惠券的表單</summary>
	public class CouponEditDto
	{
		public const string ByAmount = "amount";
		public const string ByPercent = "percent";

		/// <summary>0 是新增</summary>
		public int CouponId { get; set; }

		/// <summary>打開表單時的內容，存檔時用來檢查有沒有被別人改過</summary>
		public string? Version { get; set; }

		[Display(Name = "活動")]
		[Required(ErrorMessage = "請選擇活動")]
		public int? CampaignId { get; set; }

		[Display(Name = "使用門檻")]
		[Required(ErrorMessage = "請選擇使用門檻")]
		public int? RuleId { get; set; }

		[Display(Name = "優惠券名稱")]
		[Required(ErrorMessage = "請填優惠券名稱")]
		[StringLength(100, ErrorMessage = "優惠券名稱最多 100 字")]
		public string CouponName { get; set; } = string.Empty;

		[Display(Name = "優惠碼")]
		[Required(ErrorMessage = "請填優惠碼")]
		[StringLength(50, ErrorMessage = "優惠碼最多 50 字")]
		[RegularExpression("^(?=.*[A-Za-z])[A-Za-z0-9_-]+$", ErrorMessage = "只能用英文字母、數字、- 和 _，而且至少要有一個字母")]
		public string CouponCode { get; set; } = string.Empty;

		[Display(Name = "開始時間")]
		[Required(ErrorMessage = "請填開始時間")]
		public DateTime? StartDate { get; set; }

		[Display(Name = "結束時間")]
		public DateTime? EndDate { get; set; }

		[Display(Name = "折抵方式")]
		public string DiscountType { get; set; } = ByAmount;

		[Display(Name = "折抵")]
		[Required(ErrorMessage = "請填折抵多少")]
		[Range(1, 100000, ErrorMessage = "請填 1 到 100,000 的整數")]
		public int? Discount { get; set; }

		[Display(Name = "總數量")]
		[Required(ErrorMessage = "請填總數量")]
		[Range(1, 100_000_000, ErrorMessage = "請填 1 以上的整數")]
		public int? TotQty { get; set; }

		[Display(Name = "每人限領")]
		[Required(ErrorMessage = "請填每人限領幾張")]
		[Range(1, 1000, ErrorMessage = "請填 1 到 1,000 的整數")]
		public int? UserLimit { get; set; } = 1;

		[Display(Name = "每年重新計算")]
		public bool IsYearly { get; set; }

		/// <summary>限定的會員等級；空的是所有會員</summary>
		public List<string> RankIds { get; set; } = [];

		[Display(Name = "領取後有效時數")]
		[Required(ErrorMessage = "請填領取後有效時數，不限制請填 0")]
		[Range(0, 87600, ErrorMessage = "請填 0 到 87,600 的整數，0 是不限制")]
		public int? ValidHours { get; set; } = 24;

		[Display(Name = "啟用")]
		public bool IsActive { get; set; } = true;
	}

	/// <summary>表單畫面要的選項與說明</summary>
	public class CouponFormDto : CouponEditDto
	{
		/// <summary>生日禮、新客優惠、翻牌遊戲與推薦碼的券：系統靠名稱與優惠碼辨識，不能改</summary>
		public bool IsReserved { get; set; }

		public int LeftQty { get; set; }
		public int ClaimedQty { get; set; }
		public List<CampaignOptionDto> Campaigns { get; set; } = new();
		public List<CouponRuleOptionDto> Rules { get; set; } = new();

		/// <summary>可以限定的會員等級，由低到高</summary>
		public List<RankOptionDto> Ranks { get; set; } = new();
		public AuditInfoDto? Audit { get; set; }
	}

	/// <summary>可以選的活動。Note 是「已停用」「已結束」，只有修改既有的券時才會出現</summary>
	public record CampaignOptionDto(int CampaignId, string Name, DateTime StartDate, DateTime? EndDate, string? Note)
	{
		public string Period => EndDate is { } end ? $"{StartDate:yyyy/MM/dd} ～ {end:yyyy/MM/dd}" : $"{StartDate:yyyy/MM/dd} 起，沒有結束日";
	}

	public record RankOptionDto(string RankId, string Name);

	public record CouponRuleOptionDto(int RuleId, string? Threshold, string? Description, bool IsActive)
	{
		public string Label => $"滿 {ThresholdText(Threshold)}"
			+ (string.IsNullOrWhiteSpace(Description) ? "" : $"｜{Description}")
			+ (IsActive ? "" : "（已停用）");

		/// <summary>門檻在資料庫是文字欄位，不是數字時照原文顯示</summary>
		public static string ThresholdText(string? threshold)
			=> decimal.TryParse(threshold, out var amount) ? $"{amount:#,0.##} 元" : threshold ?? "0 元";
	}

	/// <summary>使用門檻清單的一列</summary>
	public class CouponRuleRowDto
	{
		public int RuleId { get; set; }
		public string? Threshold { get; set; }
		public string? Description { get; set; }
		public bool IsActive { get; set; }
		public int CouponCount { get; set; }
	}

	/// <summary>新增、修改使用門檻的表單</summary>
	public class CouponRuleEditDto
	{
		/// <summary>0 是新增</summary>
		public int RuleId { get; set; }

		/// <summary>打開表單時的版本，存檔時用來判斷有沒有被別人改過</summary>
		public string? Version { get; set; }

		[Display(Name = "滿多少元才能用")]
		[Required(ErrorMessage = "請填金額，沒有門檻請填 0")]
		[Range(0, 10_000_000, ErrorMessage = "請填 0 到 10,000,000 的整數")]
		public int? Threshold { get; set; }

		[Display(Name = "說明")]
		[StringLength(500, ErrorMessage = "說明最多 500 字")]
		public string? Description { get; set; }

		[Display(Name = "啟用")]
		public bool IsActive { get; set; } = true;

		/// <summary>有幾張優惠券在用，只給畫面看</summary>
		public int CouponCount { get; set; }
	}
}
