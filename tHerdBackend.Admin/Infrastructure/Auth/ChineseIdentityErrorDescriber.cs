using Microsoft.AspNetCore.Identity;

namespace tHerdBackend.Admin.Infrastructure.Auth
{
	/// <summary>
	/// 後台畫面是中文，Identity 回報的錯誤訊息也用中文（代碼維持原樣）。
	/// </summary>
	public class ChineseIdentityErrorDescriber : IdentityErrorDescriber
	{
		private static IdentityError Error(string code, string description) =>
			new() { Code = code, Description = description };

		public override IdentityError DefaultError() =>
			Error(nameof(DefaultError), "發生未預期的錯誤。");

		public override IdentityError ConcurrencyFailure() =>
			Error(nameof(ConcurrencyFailure), "資料已被其他人更新，請重新整理後再試。");

		public override IdentityError PasswordMismatch() =>
			Error(nameof(PasswordMismatch), "目前密碼不正確。");

		public override IdentityError InvalidToken() =>
			Error(nameof(InvalidToken), "連結無效或已過期，請重新申請。");

		public override IdentityError InvalidUserName(string? userName) =>
			Error(nameof(InvalidUserName), $"帳號「{userName}」格式不正確。");

		public override IdentityError InvalidEmail(string? email) =>
			Error(nameof(InvalidEmail), $"Email「{email}」格式不正確。");

		public override IdentityError DuplicateUserName(string userName) =>
			Error(nameof(DuplicateUserName), $"帳號「{userName}」已經有人使用。");

		public override IdentityError DuplicateEmail(string email) =>
			Error(nameof(DuplicateEmail), $"Email「{email}」已經有人使用。");

		public override IdentityError InvalidRoleName(string? role) =>
			Error(nameof(InvalidRoleName), $"角色名稱「{role}」不正確。");

		public override IdentityError DuplicateRoleName(string role) =>
			Error(nameof(DuplicateRoleName), $"角色名稱「{role}」已經存在。");

		public override IdentityError UserAlreadyInRole(string role) =>
			Error(nameof(UserAlreadyInRole), $"這個帳號已經是「{role}」。");

		public override IdentityError UserNotInRole(string role) =>
			Error(nameof(UserNotInRole), $"這個帳號不是「{role}」。");

		public override IdentityError PasswordTooShort(int length) =>
			Error(nameof(PasswordTooShort), $"密碼至少需要 {length} 個字元。");

		public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
			Error(nameof(PasswordRequiresUniqueChars), $"密碼至少需要 {uniqueChars} 種不同的字元。");

		public override IdentityError PasswordRequiresNonAlphanumeric() =>
			Error(nameof(PasswordRequiresNonAlphanumeric), "密碼需要至少一個符號。");

		public override IdentityError PasswordRequiresDigit() =>
			Error(nameof(PasswordRequiresDigit), "密碼需要至少一個數字。");

		public override IdentityError PasswordRequiresLower() =>
			Error(nameof(PasswordRequiresLower), "密碼需要至少一個英文小寫字母。");

		public override IdentityError PasswordRequiresUpper() =>
			Error(nameof(PasswordRequiresUpper), "密碼需要至少一個英文大寫字母。");
	}
}
