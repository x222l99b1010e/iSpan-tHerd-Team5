using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	/// <summary>會員改自己的資料、密碼與大頭貼</summary>
	public class MemberProfileService
	{
		private const int MaxAvatarMegaBytes = 5;

		private readonly ApplicationDbContext _app;
		private readonly UserManager<ApplicationUser> _users;
		private readonly LockoutGuard _guard;
		private readonly IRefreshTokenService _refreshTokens;
		private readonly ISysAssetFileService _files;
		private readonly ISysAssetFileRepository _assets;

		public MemberProfileService(ApplicationDbContext app, UserManager<ApplicationUser> users, LockoutGuard guard, IRefreshTokenService refreshTokens,
			ISysAssetFileService files, ISysAssetFileRepository assets)
		{
			_app = app;
			_users = users;
			_guard = guard;
			_refreshTokens = refreshTokens;
			_files = files;
			_assets = assets;
		}

		public async Task SaveAsync(ApplicationUser user, MemberProfileDto form)
		{
			var error = UserProfileRules.CheckProfile(form.LastName, form.FirstName, form.PhoneNumber, form.Address,
				form.Gender, user.Gender, form.BirthDate, TaiwanTime.Today);
			if (error != null) throw new UserFacingException(error);

			user.LastName = form.LastName!.Trim();
			user.FirstName = form.FirstName!.Trim();
			user.PhoneNumber = Clean(form.PhoneNumber);
			user.Address = Clean(form.Address);
			user.BirthDate = form.BirthDate?.Date;
			if (Clean(form.Gender) is { } gender) user.Gender = gender;
			await UpdateAsync(user);
		}

		/// <summary>改密碼會更新安全戳記，續期憑證也一起作廢，其他裝置都要重新登入</summary>
		public async Task ChangePasswordAsync(ApplicationUser user, string? oldPassword, string? newPassword)
		{
			if (string.IsNullOrEmpty(newPassword)) throw new UserFacingException("請輸入新密碼");
			if (newPassword.Length > UserProfileRules.MaxPasswordLength) throw new UserFacingException($"密碼最多 {UserProfileRules.MaxPasswordLength} 字");
			await _guard.RequirePasswordAsync(user, oldPassword, "目前的密碼不正確");
			if (newPassword == oldPassword) throw new UserFacingException("新密碼和目前的密碼一樣，請換一組");

			// 上面檢查密碼時會記錯誤次數，不能放進交易裡，否則失敗時次數也被還原
			await _app.InTransactionAsync(async () =>
			{
				AccountEditor.Ensure(await _users.ChangePasswordAsync(user, oldPassword!, newPassword));
				await _users.ClearHandedPasswordAsync(user);
				await UpdateAsync(user);
				await _refreshTokens.RevokeAllForUserAsync(user.Id, "password changed");
				return true;
			});
		}

		#region 大頭貼

		public async Task<UploadedAsset> ChangeAvatarAsync(ApplicationUser user, IFormFile? file, CancellationToken ct = default)
		{
			if (file == null) throw new UserFacingException("請選擇圖片檔案");
			if (!AssetUploadRules.Types.TryGetValue(AssetUploadRules.GetExtension(file.FileName), out var type) || !type.IsImage)
				throw new UserFacingException($"大頭貼請用 {AssetUploadRules.ImageFormats} 圖片");
			if (file.Length > MaxAvatarMegaBytes * 1024 * 1024) throw new UserFacingException($"圖片最多 {MaxAvatarMegaBytes} MB");

			var upload = new AssetFileUploadDto { ModuleId = "USER", ProgId = "Avatar", Meta = [new() { File = file, AltText = "會員大頭貼" }] };
			var uploaded = (await _files.UploadAsync(upload, ct)).Files[0];

			var oldId = user.ImgId;
			user.ImgId = uploaded.FileId;
			try
			{
				await UpdateAsync(user);
			}
			catch
			{
				await _assets.DeleteImage(uploaded.FileId, CancellationToken.None);
				throw;
			}
			await DropAvatarFileAsync(oldId);
			return uploaded;
		}

		public async Task RemoveAvatarAsync(ApplicationUser user)
		{
			if (user.ImgId is not { } oldId) return;
			user.ImgId = null;
			await UpdateAsync(user);
			await DropAvatarFileAsync(oldId);
		}

		/// <summary>圖庫裡不再使用的大頭貼標成刪除；圖片可能是後台從圖庫選的，別的帳號還在用就留著</summary>
		public async Task DropAvatarFileAsync(int? fileId)
		{
			if (fileId is not > 0 || await _users.Users.AnyAsync(u => u.ImgId == fileId)) return;
			await _assets.DeleteImage(fileId.Value, CancellationToken.None);
		}

		#endregion

		private async Task UpdateAsync(ApplicationUser user)
		{
			user.RevisedDate = TaiwanTime.Now;
			AccountEditor.Ensure(await _users.UpdateAsync(user));
		}

		private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
	}
}
