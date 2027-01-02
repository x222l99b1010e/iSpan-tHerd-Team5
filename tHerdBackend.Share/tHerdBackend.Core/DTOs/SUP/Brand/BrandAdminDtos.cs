using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Core.DTOs.SUP.Brand
{
	/// <summary>品牌清單的查詢條件</summary>
	public class BrandFilter
	{
		public string? Keyword { get; set; }
		public int? SupplierId { get; set; }

		public BrandDiscountState? Discount { get; set; }
		public bool? Active { get; set; }
		public bool? Featured { get; set; }
	}

	[JsonConverter(typeof(JsonStringEnumConverter))]
	public enum BrandDiscountState
	{
		/// <summary>沒有設定</summary>
		None,
		Upcoming,
		Running,
		Ended
	}

	/// <summary>品牌折扣。開始日、結束日都含當天，是否進行中一律依日期判斷</summary>
	public class BrandDiscountInfoDto
	{
		public decimal? Rate { get; set; }
		public DateOnly? StartDate { get; set; }
		public DateOnly? EndDate { get; set; }

		public BrandDiscountState State
		{
			get
			{
				if (Rate is not (> 0 and < 1) || StartDate == null || EndDate == null) return BrandDiscountState.None;
				var today = DateOnly.FromDateTime(TaiwanTime.Today);
				return today < StartDate ? BrandDiscountState.Upcoming
					: today > EndDate ? BrandDiscountState.Ended
					: BrandDiscountState.Running;
			}
		}

		/// <summary>0.85 顯示成「8.5 折」</summary>
		public string Text => Rate is > 0 ? $"{Rate * 10:0.##} 折" : "";
	}

	/// <summary>品牌清單的一列</summary>
	public class BrandRowDto
	{
		public int BrandId { get; set; }
		public string BrandName { get; set; } = string.Empty;
		public string BrandCode { get; set; } = string.Empty;
		public int? SupplierId { get; set; }
		public string? SupplierName { get; set; }
		public bool IsFeatured { get; set; }
		public bool IsActive { get; set; }
		public BrandDiscountInfoDto Discount { get; set; } = new();

		/// <summary>前台正在用的版面版本；沒有代表用預設版面</summary>
		public string? LayoutVersion { get; set; }

		/// <summary>上架中的商品數。停用品牌不會讓商品下架，停用前要提醒</summary>
		public int PublishedCount { get; set; }
	}

	public class BrandDetailsDto : BrandRowDto
	{
		public int ProductCount { get; set; }
		public int FavoriteCount { get; set; }
		public string? BannerUrl { get; set; }
		public string? LogoUrl { get; set; }
		public string? SideImageUrl { get; set; }
		public AuditInfoDto Audit { get; set; } = new();
	}

	/// <summary>新增、修改品牌的表單</summary>
	public class BrandEditDto
	{
		/// <summary>0 是新增</summary>
		public int BrandId { get; set; }

		/// <summary>打開表單時資料的最後異動時間，存檔時用來檢查有沒有被別人改過</summary>
		public long Version { get; set; }

		[Display(Name = "品牌名稱")]
		[Required(ErrorMessage = "請填品牌名稱")]
		[StringLength(100, ErrorMessage = "品牌名稱最多 100 字")]
		public string BrandName { get; set; } = string.Empty;

		[Display(Name = "品牌簡碼")]
		[Required(ErrorMessage = "請填品牌簡碼")]
		[RegularExpression("^[A-Za-z0-9]{1,10}$", ErrorMessage = "品牌簡碼只能是 10 字內的英文或數字")]
		public string BrandCode { get; set; } = string.Empty;

		[Display(Name = "供應商")]
		public int? SupplierId { get; set; }

		public int? LogoImgId { get; set; }
		public string? LogoUrl { get; set; }

		/// <summary>品牌頁重點說明旁的圖片</summary>
		public int? SideImgId { get; set; }
		public string? SideImageUrl { get; set; }

		[Display(Name = "精選品牌")]
		public bool IsFeatured { get; set; }

		[Display(Name = "啟用")]
		public bool IsActive { get; set; } = true;

		/// <summary>上架中的商品數，停用前提醒用</summary>
		public int PublishedCount { get; set; }
	}

	/// <summary>設定品牌折扣的表單</summary>
	public class BrandDiscountEditDto : IValidatableObject
	{
		public int BrandId { get; set; }

		/// <summary>打開表單時資料的最後異動時間</summary>
		public long Version { get; set; }

		[Display(Name = "折數")]
		[Required(ErrorMessage = "請填折數")]
		[Range(0.1, 9.9, ErrorMessage = "折數需介於 0.1 到 9.9")]
		public decimal? Folds { get; set; }

		[Display(Name = "開始日")]
		[Required(ErrorMessage = "請選開始日")]
		public DateOnly? StartDate { get; set; }

		[Display(Name = "結束日")]
		[Required(ErrorMessage = "請選結束日")]
		public DateOnly? EndDate { get; set; }

		public IEnumerable<ValidationResult> Validate(ValidationContext context)
		{
			if (EndDate < StartDate) yield return new ValidationResult("結束日不能早於開始日", new[] { nameof(EndDate) });
		}
	}

	/// <summary>打開折扣表單時的內容；Current 是目前設定的折扣</summary>
	public record BrandDiscountFormDto(string BrandName, bool BrandActive, BrandDiscountInfoDto Current, BrandDiscountEditDto Form);
}
