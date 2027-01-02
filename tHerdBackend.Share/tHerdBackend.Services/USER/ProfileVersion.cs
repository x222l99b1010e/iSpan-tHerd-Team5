using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Services.USER
{
	/// <summary>
	/// 本人改個人資料時的版本。只看那一頁能改的欄位：帳號的 ConcurrencyStamp 連輸錯密碼、換大頭貼都會變，
	/// 拿來比對會把沒有衝突的也擋下來
	/// </summary>
	public static class ProfileVersion
	{
		public static string Of(string? lastName, string? firstName, string? email, string? phone, string? gender, DateTime? birthDate, string? address)
			=> ContentVersion.Of(lastName, firstName, email, phone, gender, birthDate, address);

		public static string Of(ApplicationUser user)
			=> Of(user.LastName, user.FirstName, user.Email, user.PhoneNumber, user.Gender, user.BirthDate, user.Address);

		/// <param name="version">打開頁面時的版本</param>
		public static void Ensure(ApplicationUser user, string? version)
		{
			if (Of(user) != version)
				throw new UserFacingException("您的資料剛在別的地方改過（另一個分頁，或管理員幫您改的）。請先複製這裡改的內容，重新整理頁面再修改");
		}
	}
}
