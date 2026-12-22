using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.CS
{
	/// <summary>FAQ 分類清單的一列。客服工單的問題分類也是用這些分類</summary>
	public class FaqCategoryRowDto
	{
		public int CategoryId { get; set; }
		public string CategoryName { get; set; } = string.Empty;
		public string? Parent { get; set; }
		public int OrderSeq { get; set; }
		public bool IsActive { get; set; }
		public int ActiveFaqs { get; set; }
		public int TotalFaqs { get; set; }
		public int Tickets { get; set; }
		public DateTime ChangedDate { get; set; }
	}

	/// <summary>新增、修改 FAQ 分類的表單</summary>
	public class FaqCategoryEditDto
	{
		/// <summary>0 是新增</summary>
		public int CategoryId { get; set; }

		/// <summary>打開表單時資料的最後異動時間，存檔時用來檢查有沒有被別人改過</summary>
		public long Version { get; set; }

		[Display(Name = "分類名稱")]
		[Required(ErrorMessage = "請填分類名稱")]
		[StringLength(100, ErrorMessage = "分類名稱最多 100 字")]
		public string CategoryName { get; set; } = string.Empty;

		[Display(Name = "上層分類")]
		public int? ParentCategoryId { get; set; }

		[Display(Name = "排序")]
		[Required(ErrorMessage = "請填排序")]
		[Range(0, 999_999, ErrorMessage = "請填 0 到 999,999 的整數")]
		public int? OrderSeq { get; set; }

		[Display(Name = "啟用")]
		public bool IsActive { get; set; } = true;
	}

	public class FaqCategoryFormDto : FaqCategoryEditDto
	{
		/// <summary>可以選的上層分類，不含自己和自己底下的</summary>
		public List<FaqCategoryOptionDto> Parents { get; set; } = new();

		public DateTime? CreatedDate { get; set; }
		public DateTime? RevisedDate { get; set; }
	}
}
