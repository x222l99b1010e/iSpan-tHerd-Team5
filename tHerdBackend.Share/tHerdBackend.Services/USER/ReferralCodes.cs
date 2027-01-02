using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	/// <summary>每位會員一組推薦碼，註冊和後台新增會員都在建立帳號時給</summary>
	public static class ReferralCodes
	{
		public static async Task<string> NewAsync(UserManager<ApplicationUser> users, CancellationToken ct = default)
		{
			while (true)
			{
				var code = "REF-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
				if (!await users.Users.AnyAsync(u => u.ReferralCode == code, ct)) return code;
			}
		}
	}
}
