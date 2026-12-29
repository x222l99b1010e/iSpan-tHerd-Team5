using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using tHerdBackend.Core.DTOs.USER;

namespace tHerdBackend.Infra.Models
{
	public class RefreshToken
	{
		[Key]
		public long Id { get; set; }

		[Required]
		public string UserId { get; set; } = default!;

		/// <summary>憑證的雜湊，不存憑證本身</summary>
		[Required]
		public string TokenHash { get; set; } = default!;

		[Required]
		public DateTime ExpiresAtUtc { get; set; }

		public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

		/// <summary>換過新的一張，或是登出的時間</summary>
		public DateTime? RevokedAtUtc { get; set; }

		/// <summary>換成的那一張；沒送到瀏覽器就被重發蓋掉的，指回原本那張</summary>
		public long? ReplacedByTokenId { get; set; }

		/// <summary>一起發出的登入憑證編號，只留作紀錄</summary>
		[Required]
		public string JwtId { get; set; } = default!;

		[ForeignKey(nameof(UserId))]
		public ApplicationUser? User { get; set; }
	}
}
