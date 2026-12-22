namespace tHerdBackend.Core.Exceptions
{
	/// <summary>
	/// 預期內、可以直接顯示給使用者的錯誤（例如數量不合法、商品已下架）。
	/// API 捕捉到這個例外時回 400 與 Message；其他例外一律只記 log、回固定訊息。
	/// </summary>
	public class UserFacingException : Exception
	{
		/// <summary>存檔時版本對不上</summary>
		public const string ChangedByOthers = "這筆資料剛被別人修改過。請先複製您改的內容，重新打開再修改";

		public UserFacingException(string message, string? field = null) : base(message) => Field = field;

		/// <summary>表單上哪一欄的問題；後台會把訊息標在該欄位下方</summary>
		public string? Field { get; }
	}
}
