using Microsoft.Data.SqlClient;

namespace tHerdBackend.Core.Exceptions
{
	/// <summary>資料庫擋下寫入的原因。EF 會把 SqlException 包在裡面，死結還會多包一層，所以一路往內找</summary>
	public static class SqlErrors
	{
		/// <summary>違反唯一鍵：同樣的資料已經存在</summary>
		public static bool IsDuplicate(Exception ex) => Number(ex) is 2601 or 2627;

		/// <summary>違反外鍵：要刪的資料還有人用，或指到的資料已經不在</summary>
		public static bool IsForeignKey(Exception ex) => Number(ex) == 547;

		/// <summary>兩邊同時改同一批資料，資料庫取消了這一邊，重試就好</summary>
		public static bool IsDeadlock(Exception ex) => Number(ex) == 1205;

		private static int? Number(Exception? ex)
		{
			while (ex is not (null or SqlException)) ex = ex.InnerException;
			return (ex as SqlException)?.Number;
		}
	}
}
