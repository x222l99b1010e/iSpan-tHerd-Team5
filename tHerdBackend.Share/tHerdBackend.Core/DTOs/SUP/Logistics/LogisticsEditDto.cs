using System.ComponentModel.DataAnnotations;
using tHerdBackend.Core.DTOs.Common;

namespace tHerdBackend.Core.DTOs.SUP.Logistics
{
	/// <summary>物流商清單的一列</summary>
	public class LogisticsRowDto
	{
		public int LogisticsId { get; set; }
		public string? LogisticsName { get; set; }
		public string? ShippingMethod { get; set; }
		public bool IsActive { get; set; }

		/// <summary>前台結帳可以選</summary>
		public bool IsCheckoutOption { get; set; }

		/// <summary>啟用中的運費區間數；0 的話結帳算不出運費</summary>
		public int RateCount { get; set; }

		/// <summary>運費區間總數，用來分辨「還沒有設定」和「全部停用」</summary>
		public int AllRateCount { get; set; }
	}

	public class LogisticsDetailsDto : LogisticsRowDto
	{
		public AuditInfoDto Audit { get; set; } = new();
	}

	/// <summary>新增、修改物流商的表單</summary>
	public class LogisticsEditDto
	{
		/// <summary>0 是新增</summary>
		public int LogisticsId { get; set; }

		/// <summary>打開表單時資料的最後異動時間，存檔時用來檢查有沒有被別人改過</summary>
		public long Version { get; set; }

		[Display(Name = "物流商名稱")]
		[Required(ErrorMessage = "請填物流商名稱")]
		[StringLength(50, ErrorMessage = "物流商名稱最多 50 字")]
		public string LogisticsName { get; set; } = string.Empty;

		[Display(Name = "配送方式")]
		[Required(ErrorMessage = "請填配送方式")]
		[StringLength(50, ErrorMessage = "配送方式最多 50 字")]
		public string ShippingMethod { get; set; } = string.Empty;

		[Display(Name = "前台結帳可以選")]
		public bool IsCheckoutOption { get; set; }
	}

	/// <summary>
	/// 畫面上的一段運費。重量範圍不含下限、含上限，上限 null 表示沒有上限；
	/// 訂單總重落在停用的區間時，不能選這家物流
	/// </summary>
	public class LogisticsRateRowDto
	{
		public int LogisticsRateId { get; set; }
		public string Range { get; set; } = string.Empty;
		public decimal ShippingFee { get; set; }
		public bool IsActive { get; set; }

		/// <summary>停用、刪除之後，這段重量的訂單會怎麼收費</summary>
		public string DisableEffect { get; set; } = string.Empty;
		public string DeleteEffect { get; set; } = string.Empty;
	}

	/// <summary>新增運費區間的表單</summary>
	public class LogisticsRateEditDto : IValidatableObject
	{
		private const double Max = 99999;

		public int LogisticsId { get; set; }

		[Display(Name = "超過（公斤）")]
		[Required(ErrorMessage = "請填這一段從幾公斤開始")]
		[Range(0, Max, ErrorMessage = "重量需介於 0～99999")]
		public decimal? WeightMin { get; set; }

		[Display(Name = "到（公斤）")]
		[Range(0, Max, ErrorMessage = "重量需介於 0～99999")]
		public decimal? WeightMax { get; set; }

		[Display(Name = "運費（元）")]
		[Required(ErrorMessage = "請填運費")]
		[Range(0, Max, ErrorMessage = "運費需介於 0～99999")]
		public decimal? ShippingFee { get; set; }

		public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
		{
			if (WeightMax <= WeightMin)
				yield return new ValidationResult("要比起始重量大；沒有上限請留空", new[] { nameof(WeightMax) });
		}
	}
}
