using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;

namespace tHerdBackend.USER.Rcl.Services
{
	/// <summary>
	/// 啟動時確保有必要的角色，以及至少一位能登入的超級管理員
	/// </summary>
	public static class IdentitySeeder
	{
		// 沒有任何角色的新資料庫才一起建立；之後由「角色與權限」頁維護，刪掉的不會再長回來
		private static readonly string[] ModuleAdminRoles =
			{ "會員管理員", "商品管理員", "供應鏈管理員", "活動管理員", "訂單管理員", "客服管理員", "內容管理員" };

		public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
		{
			using var scope = services.CreateScope();
			var provider = scope.ServiceProvider;
			var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(IdentitySeeder));

			await SeedRolesAsync(provider.GetRequiredService<RoleManager<ApplicationRole>>());
			await SeedSuperAdminAsync(
				provider.GetRequiredService<ApplicationDbContext>(),
				provider.GetRequiredService<UserManager<ApplicationUser>>(),
				config, logger);
		}

		private static async Task SeedRolesAsync(RoleManager<ApplicationRole> roles)
		{
			var isNewDatabase = !await roles.Roles.AnyAsync();
			var required = new[] { RoleNames.SuperAdmin, RoleNames.Member };

			foreach (var name in isNewDatabase ? required.Concat(ModuleAdminRoles) : required)
			{
				if (await roles.RoleExistsAsync(name)) continue;
				var result = await roles.CreateAsync(new ApplicationRole
				{
					Name = name,
					Description = $"{name} 的角色",
					CreatedDate = TaiwanTime.Now
				});
				ThrowIfFailed(result, $"建立角色「{name}」失敗");
			}
		}

		/// <summary>
		/// 已經有啟用中的超級管理員就什麼都不做。不用 Email 認人：Email 可以改，
		/// 照 Email 補建或補角色會多出使用初始密碼的超級管理員，或把權限給到別人
		/// </summary>
		private static async Task SeedSuperAdminAsync(ApplicationDbContext db, UserManager<ApplicationUser> users,
			IConfiguration config, ILogger logger)
		{
			var exists = await (from userRole in db.UserRoles
								join role in db.Roles on userRole.RoleId equals role.Id
								join user in db.Users on userRole.UserId equals user.Id
								where role.Name == RoleNames.SuperAdmin && user.IsActive
								select user.Id).AnyAsync();
			if (exists) return;

			var email = config["SuperAdminAccount"]?.Trim();
			var password = config["SuperAdminPassword"];
			if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
			{
				logger.LogWarning("沒有啟用中的超級管理員，也沒有設定 SuperAdminAccount、SuperAdminPassword，無法自動建立");
				return;
			}
			if (await users.FindByEmailAsync(email) != null)
			{
				logger.LogWarning("沒有啟用中的超級管理員，但 SuperAdminAccount 已經是既有帳號，不自動給它權限，請改用別的 Email");
				return;
			}

			var account = new ApplicationUser
			{
				UserName = email,
				Email = email,
				EmailConfirmed = true,
				LastName = "系統",
				FirstName = "管理員",
				Gender = UserProfileRules.DefaultGender,
				IsActive = true,
				CreatedDate = TaiwanTime.Now
			};

			await using var tx = await db.Database.BeginTransactionAsync();
			ThrowIfFailed(await users.CreateAsync(account, password), "建立超級管理員失敗");
			ThrowIfFailed(await users.AddToRoleAsync(account, RoleNames.SuperAdmin), "設定超級管理員角色失敗");
			await tx.CommitAsync();
			logger.LogInformation("已建立第一位超級管理員，請登入後修改密碼");
		}

		private static void ThrowIfFailed(IdentityResult result, string message)
		{
			if (!result.Succeeded)
				throw new InvalidOperationException($"{message}：{string.Join("、", result.Errors.Select(e => e.Description))}");
		}
	}
}
