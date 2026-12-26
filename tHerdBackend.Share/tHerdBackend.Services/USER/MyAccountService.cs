using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	public class MyAccountService : IMyAccountService
	{
		private readonly tHerdDBContext _db;
		private readonly UserManager<ApplicationUser> _users;
		private readonly SignInManager<ApplicationUser> _signIn;
		private readonly AccountEditor _editor;
		private readonly IRefreshTokenService _refreshTokens;
		private readonly ICurrentUser _me;

		public MyAccountService(tHerdDBContext db, UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
			AccountEditor editor, IRefreshTokenService refreshTokens, ICurrentUser me)
		{
			_db = db;
			_users = users;
			_signIn = signIn;
			_editor = editor;
			_refreshTokens = refreshTokens;
			_me = me;
		}

		public async Task<MyProfileDto?> GetProfileAsync(CancellationToken ct = default)
		{
			var user = await _db.AspNetUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == _me.Id, ct);
			if (user == null) return null;
			var profile = new MyProfileDto { TwoFactorEnabled = user.TwoFactorEnabled };
			profile.Fill(user);
			return profile;
		}

		public async Task UpdateProfileAsync(MyProfileDto form)
		{
			var user = await FindMeAsync();

			// Email 就是登入帳號，改它要再輸入目前密碼。密碼錯誤的次數會立刻存檔，所以要在寫入新資料之前檢查
			if (AccountEditor.IsNewEmail(user, form.Email!))
			{
				if (string.IsNullOrEmpty(form.CurrentPassword))
					throw new UserFacingException("修改 Email 需要輸入目前密碼", nameof(form.CurrentPassword));
				if (!(await _signIn.CheckPasswordSignInAsync(user, form.CurrentPassword, lockoutOnFailure: true)).Succeeded)
					throw new UserFacingException("目前密碼不正確，或帳號因連續輸錯而暫時鎖定", nameof(form.CurrentPassword));
			}

			var emailChanged = AccountEditor.Apply(user, form);
			await _editor.SaveAsync(user, "修改自己的資料");
			if (emailChanged) await _editor.SignOutAsync(user, "email changed");

			// 換發這次的登入：右上角的姓名跟著更新，也不會被上面的登出影響
			await _signIn.RefreshSignInAsync(user);
		}

		public async Task ChangePasswordAsync(MyPasswordDto form)
		{
			var user = await FindMeAsync();
			AccountEditor.Ensure(await _users.ChangePasswordAsync(user, form.OldPassword!, form.NewPassword!));
			await FinishPasswordChangeAsync(user);
		}

		public async Task<bool> HasHandedPasswordAsync() => await _users.HasHandedPasswordAsync(await FindMeAsync());

		public async Task<bool> ReplaceHandedPasswordAsync(string newPassword)
		{
			var user = await FindMeAsync();
			// 不用輸入舊密碼就能換，所以只開放給還在用管理員給的密碼的人
			if (!await _users.HasHandedPasswordAsync(user)) return false;
			if (await _users.CheckPasswordAsync(user, newPassword))
				throw new UserFacingException("新密碼不能和管理員給的一樣，請換一組", nameof(NewPasswordDto.NewPassword));

			var token = await _users.GeneratePasswordResetTokenAsync(user);
			AccountEditor.Ensure(await _users.ResetPasswordAsync(user, token, newPassword));
			await FinishPasswordChangeAsync(user);
			return true;
		}

		/// <summary>前後台共用帳號：前台的 refresh token 一起撤銷；後台這次的登入換成新的 SecurityStamp</summary>
		private async Task FinishPasswordChangeAsync(ApplicationUser user)
		{
			await _users.ClearHandedPasswordAsync(user);
			await _refreshTokens.RevokeAllForUserAsync(user.Id, "password changed");
			await _signIn.RefreshSignInAsync(user);
		}

		private async Task<ApplicationUser> FindMeAsync()
			=> await _users.FindByIdAsync(_me.Id) ?? throw new UserFacingException("找不到您的帳號，請重新登入");
	}
}
