namespace tHerdBackend.Core.DTOs.SUP.Brand
{
	public class ECPayLogisticsConfig
	{
		public string MerchantID { get; set; }
		public string HashKey { get; set; }
		public string HashIV { get; set; }
		// 注意：物流的網址參數名稱可能跟金流不一樣，依您需求設計
		public string MapUrl { get; set; }     // 電子地圖網址
		public string CreateUrl { get; set; }  // 建立訂單網址
		/// <summary>綠界選完門市後 POST 回來的後端網址（需外網可連）；未設定時使用目前站台網址</summary>
		public string? ServerReplyUrl { get; set; }
		/// <summary>選完門市後導回的前台頁面</summary>
		public string FrontendCallbackUrl { get; set; } = "http://localhost:5173/checkout/callback";
	}
}
