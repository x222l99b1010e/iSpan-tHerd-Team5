using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Core.DTOs.USER
{
	public class ApplicationUser:IdentityUser
	{

		public int UserNumberId { get; set; }
		[MaxLength(20)]
		public string LastName { get; set; } = null!;
		[MaxLength(20)]
		public string FirstName { get; set; } = null!;

		[NotMapped] // 這個屬性不會在資料庫中產生欄位
		public string FullName => $"{LastName} {FirstName}";
		public int? ImgId { get; set; }
		[MaxLength(10)]
		public string Gender { get; set; } = null!;
		public DateTime? BirthDate { get; set; }
		[MaxLength(100)]
		public string? Address { get; set; }
		[MaxLength(10)]
		public string MemberRankId { get; set; } = "MR001";
		[MaxLength(20)]
		public string? ReferralCode { get; set; }
		[MaxLength(20)]
		public string? UsedReferralCode { get; set; }
		public DateTime CreatedDate { get; set; } = TaiwanTime.Now;
		public DateTime? RevisedDate { get; set; }
		public DateTime? LastLoginDate { get; set; }
		public bool IsActive{ get; set; } = true;
		public DateTime? ActivationDate { get; set; }
		public int? Creator { get; set; }
		public int? Reviser{ get; set; }
	}
}
