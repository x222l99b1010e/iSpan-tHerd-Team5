using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	public class MyAccountService : IMyAccountService
	{
		private readonly tHerdDBContext _db;
		private readonly ApplicationDbContext _app;
		private readonly UserManager<ApplicationUser> _users;
		private readonly SignInManager<ApplicationUser> _signIn;
		private readonly AccountEditor _editor;
		private readonly OwnPassword _password;
		private readonly ICurrentUser _me;

		public MyAccountService(tHerdDBContext db, ApplicationDbContext app, UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
			AccountEditor editor, OwnPassword password, ICurrentUser me)
		{
			_db = db;
			_app = app;
			_users = users;
			_signIn = signIn;
			_editor = editor;
			_password = password;
			_me = me;
		}

		public async Task<MyProfileDto?> GetProfileAsync(CancellationToken ct = default)
		{
			var user = await _db.AspNetUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == _me.Id, ct);
			if (user == null) return null;
			var profile = new MyProfileDto { TwoFactorEnabled = user.TwoFactorEnabled };
			profile.Fill(user);
			profile.Version = ProfileVersion.Of(user.LastName, user.FirstName, user.Email, user.PhoneNumber, user.Gender, user.BirthDate, user.Address);
			return profile;
		}

		public async Task<string> UpdateProfileAsync(MyProfileDto form)
		{
			var user = await FindMeAsync();
			ProfileVersion.Ensure(user, form.Version);

			// Email 就是登入帳號，改它要再輸入目前密碼。密碼錯誤的次數會立刻存檔，所以要在寫入新資料之前檢查
			if (AccountEditor.IsNewEmail(user, form.Email!))
			{
				if (string.IsNullOrEmpty(form.CurrentPassword))
					throw new UserFacingException("修改電子郵件需要輸入目前密碼", nameof(form.CurrentPassword));
				if (!(await _signIn.CheckPasswordSignInAsync(user, form.CurrentPassword, lockoutOnFailure: true)).Succeeded)
					throw new UserFacingException("目前密碼不正確，或帳號因連續輸錯而暫時鎖定", nameof(form.CurrentPassword));
			}

			await _app.InTransactionAsync(async () =>
			{
				var emailChanged = AccountEditor.Apply(user, form);
				await _editor.SaveAsync(user, "修改自己的資料");
				if (emailChanged) await _editor.ChangeLoginAsync(user, "email changed");
				return true;
			});

			// 換發這次的登入：右上角的姓名跟著更新，也不會被上面的登出影響
			await _signIn.RefreshSignInAsync(user);
			return ProfileVersion.Of(user);
		}

		public async Task ChangePasswordAsync(MyPasswordDto form)
		{
			var user = await FindMeAsync();
			await _password.ChangeAsync(user, form.OldPassword, form.NewPassword);
			await _signIn.RefreshSignInAsync(user);
		}

		public async Task<bool> HasHandedPasswordAsync() => await _users.HasHandedPasswordAsync(await FindMeAsync());

		public async Task<bool> ReplaceHandedPasswordAsync(string newPassword)
		{
			var user = await FindMeAsync();
			// 不用輸入舊密碼就能換，所以只開放給還在用管理員給的密碼的人
			if (!await _users.HasHandedPasswordAsync(user)) return false;
			if (await _users.CheckPasswordAsync(user, newPassword))
				throw new UserFacingException("新密碼不能和管理員給的一樣，請換一組", nameof(NewPasswordDto.NewPassword));

			await _password.ReplaceHandedAsync(user, newPassword);
			await _signIn.RefreshSignInAsync(user);
			return true;
		}

		private async Task<ApplicationUser> FindMeAsync()
			=> await _users.FindByIdAsync(_me.Id) ?? throw new UserFacingException("找不到您的帳號，請重新登入");
	}
}
