namespace tHerdBackend.Core.DTOs.SUP.Brand
{
	/// <summary>前台顯示的品牌折扣，只有進行中的</summary>
	public class BrandDiscountDto
	{
		public int BrandId { get; set; }
		public string BrandName { get; set; } = "";

		/// <summary>0.85 是 85 折</summary>
		public decimal? DiscountRate { get; set; }

		public DateOnly? StartDate { get; set; }
		public DateOnly? EndDate { get; set; }
		public bool? IsDiscountActive { get; set; }
	}
}
