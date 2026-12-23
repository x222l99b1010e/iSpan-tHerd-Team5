using System.ComponentModel.DataAnnotations;
using tHerdBackend.Core.DTOs.Common;

namespace tHerdBackend.Core.DTOs.MKT
{
	/// <summary>新增、修改廣告的表單。各種類要填的欄位不同，由服務檢查</summary>
	public class AdEditDto
	{
		/// <summary>0 是新增</summary>
		public int AdId { get; set; }

		/// <summary>打開表單時資料的最後異動時間，存檔時用來檢查有沒有被別人改過</summary>
		public long Version { get; set; }

		[Display(Name = "廣告種類")]
		public string AdType { get; set; } = AdTypes.Carousel;

		[Display(Name = "標題")]
		[Required(ErrorMessage = "請填標題")]
		[StringLength(100, ErrorMessage = "標題最多 100 字")]
		public string Title { get; set; } = string.Empty;

		[Display(Name = "內容")]
		[StringLength(500, ErrorMessage = "內容最多 500 字")]
		public string? Content { get; set; }

		[Display(Name = "按鈕文字")]
		[StringLength(20, ErrorMessage = "按鈕文字最多 20 字")]
		public string? ButtonText { get; set; }

		[Display(Name = "按鈕連結")]
		[StringLength(255, ErrorMessage = "按鈕連結最多 255 字")]
		public string? ButtonLink { get; set; }

		[Display(Name = "開始日期")]
		[Required(ErrorMessage = "請填開始日期")]
		[DataType(DataType.Date)]
		public DateTime? StartDate { get; set; }

		[Display(Name = "結束日期")]
		[DataType(DataType.Date)]
		public DateTime? EndDate { get; set; }

		[Display(Name = "圖片")]
		public int? ImgId { get; set; }

		[Display(Name = "啟用")]
		public bool IsActive { get; set; } = true;
	}

	/// <summary>表單畫面另外要的圖片網址與建檔資訊</summary>
	public class AdFormDto : AdEditDto
	{
		public string? ImageUrl { get; set; }
		public AuditInfoDto? Audit { get; set; }
	}
}
