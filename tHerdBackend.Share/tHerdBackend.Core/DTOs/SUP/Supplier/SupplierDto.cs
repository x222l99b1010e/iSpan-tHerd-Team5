using System.ComponentModel.DataAnnotations;
using tHerdBackend.Core.DTOs.Common;

namespace tHerdBackend.Core.DTOs.SUP.Supplier
{
	/// <summary>供應商清單的一列</summary>
	public class SupplierRowDto
	{
		public int SupplierId { get; set; }
		public string? SupplierName { get; set; }
		public string? ContactName { get; set; }
		public string? Phone { get; set; }
		public string? Email { get; set; }
		public bool IsActive { get; set; }
	}

	/// <summary>下拉選單用的供應商</summary>
	public record SupplierOptionDto(int SupplierId, string SupplierName, bool IsActive)
	{
		public string Label => IsActive ? SupplierName : $"{SupplierName}（已停用）";
	}

	public class SupplierDetailsDto : SupplierRowDto
	{
		public List<string> BrandNames { get; set; } = new();
		public AuditInfoDto Audit { get; set; } = new();
	}

	/// <summary>新增、修改供應商的表單</summary>
	public class SupplierEditDto
	{
		/// <summary>0 是新增</summary>
		public int SupplierId { get; set; }

		/// <summary>打開表單時資料的最後異動時間，存檔時用來檢查有沒有被別人改過</summary>
		public long Version { get; set; }

		[Display(Name = "供應商名稱")]
		[Required(ErrorMessage = "請填供應商名稱")]
		[StringLength(100, ErrorMessage = "供應商名稱最多 100 字")]
		public string SupplierName { get; set; } = string.Empty;

		[Display(Name = "聯絡人")]
		[Required(ErrorMessage = "請填聯絡人")]
		[StringLength(50, MinimumLength = 2, ErrorMessage = "聯絡人需為 2～50 字")]
		public string ContactName { get; set; } = string.Empty;

		[Display(Name = "聯絡電話")]
		[Required(ErrorMessage = "請填聯絡電話")]
		[RegularExpression(@"^(0[2-8]\d{7,8}|09\d{8})$", ErrorMessage = "請填台灣的市話（含區碼）或手機，只填數字")]
		public string Phone { get; set; } = string.Empty;

		[Display(Name = "Email")]
		[Required(ErrorMessage = "請填 Email")]
		[EmailAddress(ErrorMessage = "Email 格式不正確")]
		[StringLength(100, ErrorMessage = "Email 最多 100 字")]
		public string Email { get; set; } = string.Empty;

		[Display(Name = "啟用")]
		public bool IsActive { get; set; } = true;
	}
}
