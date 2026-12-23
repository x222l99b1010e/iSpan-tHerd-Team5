using Microsoft.AspNetCore.Identity;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;

namespace tHerdBackend.Services.USER
{
	/// <summary>已經知道是哪個帳號時，檢查密碼或驗證碼：連續輸錯會鎖住帳號，免得拿到登入狀態的人慢慢猜</summary>
	public class LockoutGuard
	{
		private readonly UserManager<ApplicationUser> _users;

		public LockoutGuard(UserManager<ApplicationUser> users) => _users = users;

		public async Task RequirePasswordAsync(ApplicationUser user, string? password, string wrongMessage = "密碼不正確")
		{
			if (!await _users.HasPasswordAsync(user))
				throw new UserFacingException("這個帳號用 Google 登入，還沒有密碼。請先登出，用「忘記密碼」設定一組密碼");
			await RequireAsync(user, () => _users.CheckPasswordAsync(user, password ?? ""), wrongMessage);
		}

		public async Task RequireAsync(ApplicationUser user, Func<Task<bool>> check, string wrongMessage)
		{
			if (await _users.IsLockedOutAsync(user)) throw Locked();
			if (await check())
			{
				await _users.ResetAccessFailedCountAsync(user);
				return;
			}
			await _users.AccessFailedAsync(user);
			throw await _users.IsLockedOutAsync(user) ? Locked() : new UserFacingException(wrongMessage);
		}

		private UserFacingException Locked()
			=> new($"連續輸入錯誤，帳號暫時鎖住，請 {_users.Options.Lockout.DefaultLockoutTimeSpan.TotalMinutes:0} 分鐘後再試");
	}
}
