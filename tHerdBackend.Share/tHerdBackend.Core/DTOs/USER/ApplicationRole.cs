using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Core.DTOs.USER
{
	public class ApplicationRole:IdentityRole
	{
		[MaxLength(100)]
		public string? Description { get; set; }
		public DateTime CreatedDate { get; set; } = TaiwanTime.Now;
		public DateTime? RevisedDate { get; set; }
		public int Creator { get; set; }
		public int? Reviser { get; set; }
	}
}
