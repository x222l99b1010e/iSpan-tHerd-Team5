namespace tHerdBackend.Core.DTOs.USER
{
	/// <summary>後台「個人資料」頁</summary>
	public class MeProfileVm
	{
		public int UserNumberId { get; set; }
		public string? LastName { get; set; }
		public string? FirstName { get; set; }
		public string? Email { get; set; }
		public string? PhoneNumber { get; set; }
		public string? Gender { get; set; }
		public DateTime? BirthDate { get; set; }
		public string? Address { get; set; }
		public bool TwoFactorEnabled { get; set; }
	}
}
