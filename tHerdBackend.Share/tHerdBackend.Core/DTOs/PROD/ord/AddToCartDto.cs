namespace tHerdBackend.Core.DTOs.PROD.ord
{
	/// <summary>加入購物車。單價由後端取，會員身分看登入憑證，兩個都不收</summary>
	public class AddToCartDto
	{
		public int SkuId { get; set; }
		public int Qty { get; set; } = 1;

		/// <summary>訪客編號，登入的會員不用</summary>
		public string? SessionId { get; set; }
	}
}
