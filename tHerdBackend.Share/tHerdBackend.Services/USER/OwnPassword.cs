using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	/// <summary>
	/// 本人換自己的密碼，前台會員中心和後台共用。換密碼會更新安全戳記，續期憑證也一起作廢，
	/// 其他裝置都要重新登入；這幾件事要一起成功或一起不做
	/// </summary>
	public class OwnPassword
	{
		private readonly ApplicationDbContext _app;
		private readonly UserManager<ApplicationUser> _users;
		private readonly LockoutGuard _guard;
		private readonly IRefreshTokenService _refreshTokens;
		private readonly ILogger<OwnPassword> _logger;

		public OwnPassword(ApplicationDbContext app, UserManager<ApplicationUser> users, LockoutGuard guard, IRefreshTokenService refreshTokens,
			ILogger<OwnPassword> logger)
		{
			_logger = logger;
			_app = app;
			_users = users;
			_guard = guard;
			_refreshTokens = refreshTokens;
		}

		/// <summary>知道目前密碼的人換密碼，輸錯會計入帳號鎖定</summary>
		public async Task ChangeAsync(ApplicationUser user, string? oldPassword, string? newPassword)
		{
			if (string.IsNullOrEmpty(newPassword)) throw new UserFacingException("請輸入新密碼", nameof(MyPasswordDto.NewPassword));
			if (newPassword.Length > UserProfileRules.MaxPasswordLength)
				throw new UserFacingException($"密碼最多 {UserProfileRules.MaxPasswordLength} 字", nameof(MyPasswordDto.NewPassword));
			// 檢查密碼時會記錯誤次數，不能放進交易裡，否則失敗時次數也被還原
			await _guard.RequirePasswordAsync(user, oldPassword, "目前的密碼不正確", nameof(MyPasswordDto.OldPassword));
			if (newPassword == oldPassword) throw new UserFacingException("新密碼和目前的密碼一樣，請換一組", nameof(MyPasswordDto.NewPassword));

			await _app.InTransactionAsync(async () =>
			{
				AccountEditor.Ensure(await _users.ChangePasswordAsync(user, oldPassword!, newPassword));
				await FinishAsync(user, "password changed");
				return true;
			});
			_logger.LogInformation("帳號 {UserNumberId} 修改了自己的密碼", user.UserNumberId);
		}

		/// <summary>把管理員給的密碼換成自己的。不用輸入舊密碼，所以呼叫前要確認帳號有 <see cref="HandedPassword"/> 的記號</summary>
		public async Task ReplaceHandedAsync(ApplicationUser user, string newPassword)
		{
			await _app.InTransactionAsync(async () =>
			{
				var token = await _users.GeneratePasswordResetTokenAsync(user);
				AccountEditor.Ensure(await _users.ResetPasswordAsync(user, token, newPassword));
				await FinishAsync(user, "password changed");
				return true;
			});
			_logger.LogInformation("帳號 {UserNumberId} 把管理員給的密碼換成自己的", user.UserNumberId);
		}

		/// <summary>用信裡的連結設定新密碼，帳號不存在、停用和連結失效都回同一個訊息</summary>
		public async Task ResetByLinkAsync(ApplicationUser? user, string token, string newPassword)
		{
			await _app.InTransactionAsync(async () =>
			{
				if (user is not { IsActive: true }) throw LinkExpired();

				// 設成和原本一樣的不算換過，也不說出來：這時還沒確認連結有沒有效，說了會被拿來猜別人的密碼
				var isSame = await _users.CheckPasswordAsync(user, newPassword);
				if (!(await _users.ResetPasswordAsync(user, token, newPassword)).Succeeded) throw LinkExpired();

				// 收得到信就證明信箱是本人的；多半是輸錯被鎖住才來重設，一併解除鎖定
				user.EmailConfirmed = true;
				user.LockoutEnd = null;
				user.AccessFailedCount = 0;
				await FinishAsync(user, "password reset by email link", keepMark: isSame);
				return true;
			});
			_logger.LogInformation("帳號 {UserNumberId} 用信裡的連結重設了密碼", user!.UserNumberId);
		}

		private static UserFacingException LinkExpired() => new("連結已經失效或用過了，請重新申請");

		private async Task FinishAsync(ApplicationUser user, string reason, bool keepMark = false)
		{
			if (!keepMark) await _users.ClearHandedPasswordAsync(user);
			user.RevisedDate = TaiwanTime.Now;
			AccountEditor.Ensure(await _users.UpdateAsync(user));
			await _refreshTokens.RevokeAllForUserAsync(user.Id, reason);
		}
	}
}
