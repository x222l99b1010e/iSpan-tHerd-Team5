namespace tHerdBackend.Core.DTOs.USER;

/// <summary>會員看自己的資料：帳號資訊、儀表板，結帳時也用來帶入收件人</summary>
public class UserDetailDto
{
	public string Email { get; set; } = default!;
	public string LastName { get; set; } = default!;
	public string FirstName { get; set; } = default!;
	public string Name { get; set; } = default!;
	public string? PhoneNumber { get; set; }
	public string? Address { get; set; }
	public string Gender { get; set; } = default!;
	public DateTime? BirthDate { get; set; }
	public string? ReferralCode { get; set; }
	public string? UsedReferralCode { get; set; }
	public DateTime CreatedDate { get; set; }

	/// <summary>改個人資料時要一起送回來</summary>
	public string Version { get; set; } = default!;
}
