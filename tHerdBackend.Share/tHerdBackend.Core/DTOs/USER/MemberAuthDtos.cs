namespace tHerdBackend.Core.DTOs.USER
{
	/// <summary>登入中的會員，頁首與各頁判斷身分用</summary>
	public class MeDto
	{
		public string Id { get; set; } = "";
		public int UserNumberId { get; set; }
		public string Email { get; set; } = "";
		public string Name { get; set; } = "";
		public IReadOnlyList<string> Roles { get; set; } = [];
	}

	/// <summary>登入的結果：成功時有 AccessToken；還差一步時是另外兩個欄位之一</summary>
	public class SignInDto
	{
		public string? AccessToken { get; set; }
		public DateTime? ExpiresAt { get; set; }
		public MeDto? User { get; set; }

		/// <summary>要再輸入兩步驟驗證碼，送出時附上這個代碼</summary>
		public string? TwoFactorTicket { get; set; }

		/// <summary>密碼正確，但信箱還沒驗證</summary>
		public bool NeedsEmailConfirm { get; set; }
	}

	public class LoginDto
	{
		public string? Email { get; set; }
		public string? Password { get; set; }
		public string? RecaptchaToken { get; set; }
		public bool RememberMe { get; set; }
	}

	public class TwoFactorLoginDto
	{
		public string? Ticket { get; set; }
		public string? Code { get; set; }
	}

	public class TicketDto
	{
		public string? Code { get; set; }
	}

	public class RegisterDto
	{
		public string? Email { get; set; }
		public string? Password { get; set; }
		public string? LastName { get; set; }
		public string? FirstName { get; set; }
		public string? PhoneNumber { get; set; }
		public string? Gender { get; set; }
		public string? UsedReferralCode { get; set; }
	}

	public class EmailDto
	{
		public string? Email { get; set; }
	}

	/// <summary>信件連結帶來的帳號與憑證</summary>
	public class MailLinkDto
	{
		public string? UserId { get; set; }
		public string? Token { get; set; }
	}

	public class ResetPasswordDto : MailLinkDto
	{
		public string? NewPassword { get; set; }
	}

	public class TwoFactorStatusDto
	{
		public bool IsEnabled { get; set; }
		public int RecoveryCodesLeft { get; set; }

		/// <summary>只用 Google 登入的帳號沒有密碼，要先設定才能啟用</summary>
		public bool HasPassword { get; set; }
	}

	public class TwoFactorSetupDto
	{
		public string SharedKey { get; set; } = "";
		public string AuthenticatorUri { get; set; } = "";
	}

	public class TwoFactorSetupRequest
	{
		public string? Password { get; set; }
	}

	public class TwoFactorCodeDto
	{
		public string? Code { get; set; }
	}

	/// <summary>帳號資訊頁送來的整份資料，空的欄位代表清空（姓名必填；性別留空維持原本的）</summary>
	public class MemberProfileDto
	{
		public string? LastName { get; set; }
		public string? FirstName { get; set; }
		public string? PhoneNumber { get; set; }
		public string? Address { get; set; }
		public string? Gender { get; set; }
		public DateTime? BirthDate { get; set; }

		/// <summary>讀取資料時的版本，存檔時資料已經被改過就不覆蓋</summary>
		public string? Version { get; set; }
	}

	public class ChangePasswordDto
	{
		public string? OldPassword { get; set; }
		public string? NewPassword { get; set; }
	}

	public class DeleteAccountDto
	{
		public string? Password { get; set; }

		/// <summary>有啟用兩步驟驗證才要填</summary>
		public string? Code { get; set; }
	}
}
