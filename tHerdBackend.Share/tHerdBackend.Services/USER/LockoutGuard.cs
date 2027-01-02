using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	public enum AttemptResult
	{
		Passed,
		Wrong,
		LockedOut
	}

	/// <summary>已經知道是哪個帳號時，檢查密碼或驗證碼：連續輸錯會鎖住帳號，免得拿到登入狀態的人慢慢猜</summary>
	public class LockoutGuard
	{
		private readonly ApplicationDbContext _app;
		private readonly UserManager<ApplicationUser> _users;
		private readonly ILogger<LockoutGuard> _logger;

		public LockoutGuard(ApplicationDbContext app, UserManager<ApplicationUser> users, ILogger<LockoutGuard> logger)
		{
			_app = app;
			_users = users;
			_logger = logger;
		}

		public async Task RequirePasswordAsync(ApplicationUser user, string? password, string wrongMessage = "密碼不正確", string? field = null)
		{
			if (!await _users.HasPasswordAsync(user))
				throw new UserFacingException("這個帳號用 Google 登入，還沒有密碼。請先登出，用「忘記密碼」設定一組密碼", field);
			await RequireAsync(user, () => _users.CheckPasswordAsync(user, password ?? ""), wrongMessage, field);
		}

		public async Task RequireAsync(ApplicationUser user, Func<Task<bool>> check, string wrongMessage, string? field = null)
		{
			switch (await TryAsync(user, check))
			{
				case AttemptResult.LockedOut:
					throw new UserFacingException($"連續輸入錯誤，帳號暫時鎖住，請 {_users.Options.Lockout.DefaultLockoutTimeSpan.TotalMinutes:0} 分鐘後再試", field);
				case AttemptResult.Wrong:
					throw new UserFacingException(wrongMessage, field);
			}
		}

		/// <summary>檢查一次，輸錯就記一次。剛好鎖住的那一次也回 LockedOut</summary>
		/// <param name="resetOnPass">通過時錯誤次數要不要歸零</param>
		public Task<AttemptResult> TryAsync(ApplicationUser user, Func<Task<bool>> check, bool resetOnPass = true)
			=> _app.InTurnAsync(user, async () =>
			{
				if (await _users.IsLockedOutAsync(user)) return AttemptResult.LockedOut;
				if (await check())
				{
					if (resetOnPass) AccountEditor.Ensure(await _users.ResetAccessFailedCountAsync(user));
					return AttemptResult.Passed;
				}

				AccountEditor.Ensure(await _users.AccessFailedAsync(user));
				var isLockedOut = await _users.IsLockedOutAsync(user);
				_logger.LogWarning("帳號 {UserNumberId} 的密碼或驗證碼不正確{Result}", user.UserNumberId, isLockedOut ? "，已經鎖住" : "");
				return isLockedOut ? AttemptResult.LockedOut : AttemptResult.Wrong;
			});
	}
}
