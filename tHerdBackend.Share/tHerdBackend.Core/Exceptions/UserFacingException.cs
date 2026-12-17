namespace tHerdBackend.Core.Exceptions
{
	/// <summary>
	/// 預期內、可以直接顯示給使用者的錯誤（例如數量不合法、商品已下架）。
	/// API 捕捉到這個例外時回 400 與 Message；其他例外一律只記 log、回固定訊息。
	/// </summary>
	public class UserFacingException : Exception
	{
		public UserFacingException(string message) : base(message) { }
	}
}
