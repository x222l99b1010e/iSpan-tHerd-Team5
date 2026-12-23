namespace tHerdBackend.Core.DTOs.SUP.Brand
{
	/// <summary>設定檔的 ECPay:Logistics 區段，超商選門市用</summary>
	public class ECPayLogisticsConfig
	{
		public string MerchantID { get; set; } = "";

		/// <summary>電子地圖網址；沒有設定時用綠界的測試環境</summary>
		public string? MapUrl { get; set; }

		/// <summary>綠界選完門市後 POST 回來的後端網址（需外網可連）；未設定時使用目前站台網址</summary>
		public string? ServerReplyUrl { get; set; }
	}
}
