using Microsoft.Data.SqlClient;

namespace tHerdBackend.Core.Exceptions
{
	/// <summary>資料庫擋下寫入的原因。EF 會把 SqlException 包在裡面，兩種情況都認得</summary>
	public static class SqlErrors
	{
		/// <summary>違反唯一鍵：同樣的資料已經存在</summary>
		public static bool IsDuplicate(Exception ex) => Number(ex) is 2601 or 2627;

		/// <summary>違反外鍵：要刪的資料還有人用，或指到的資料已經不在</summary>
		public static bool IsForeignKey(Exception ex) => Number(ex) == 547;

		private static int? Number(Exception ex) => (ex as SqlException ?? ex.InnerException as SqlException)?.Number;
	}
}
