using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	/// <summary>兩步驟驗證：設定、啟用、停用與檢查驗證碼，前台會員和後台員工共用</summary>
	public class TwoFactorService
	{
		private const int RecoveryCodeCount = 10;

		private readonly ApplicationDbContext _app;
		private readonly UserManager<ApplicationUser> _users;
		private readonly LockoutGuard _guard;
		private readonly ILogger<TwoFactorService> _logger;

		public TwoFactorService(ApplicationDbContext app, UserManager<ApplicationUser> users, LockoutGuard guard, ILogger<TwoFactorService> logger)
		{
			_app = app;
			_users = users;
			_guard = guard;
			_logger = logger;
		}

		public async Task<TwoFactorStatusDto> GetStatusAsync(ApplicationUser user) => new()
		{
			IsEnabled = user.TwoFactorEnabled,
			RecoveryCodesLeft = user.TwoFactorEnabled ? await _users.CountRecoveryCodesAsync(user) : 0,
			HasPassword = await _users.HasPasswordAsync(user)
		};

		/// <summary>換一把新的金鑰給驗證器掃描。金鑰只在這裡給一次，已經啟用的帳號拿不到</summary>
		public async Task<TwoFactorSetupDto> StartSetupAsync(ApplicationUser user, string? password)
		{
			if (user.TwoFactorEnabled) throw new UserFacingException("兩步驟驗證已經啟用。要換手機或驗證器，請先停用再重新設定");
			return await RestartSetupAsync(user, password, "tHerd");
		}

		/// <summary>和 <see cref="StartSetupAsync"/> 一樣，但已經啟用的也能換，新的驗證器設定好之前先停用</summary>
		/// <param name="issuer">驗證器裡顯示的網站名稱</param>
		public async Task<TwoFactorSetupDto> RestartSetupAsync(ApplicationUser user, string? password, string issuer)
		{
			await _guard.RequirePasswordAsync(user, password);

			var key = await _app.InTransactionAsync(async () =>
			{
				if (user.TwoFactorEnabled)
				{
					AccountEditor.Ensure(await _users.SetTwoFactorEnabledAsync(user, false));
					_logger.LogInformation("帳號 {UserNumberId} 停用兩步驟驗證，準備換驗證器", user.UserNumberId);
				}
				AccountEditor.Ensure(await _users.ResetAuthenticatorKeyAsync(user));
				return await _users.GetAuthenticatorKeyAsync(user) ?? throw new InvalidOperationException("沒有產生驗證器金鑰");
			});
			var name = Uri.EscapeDataString(issuer);
			return new TwoFactorSetupDto
			{
				SharedKey = string.Join(' ', key.Chunk(4).Select(part => new string(part))),
				AuthenticatorUri = $"otpauth://totp/{name}:{Uri.EscapeDataString(user.Email!)}?secret={key}&issuer={name}&digits=6"
			};
		}

		/// <summary>驗證器掃描後輸入第一組驗證碼才算啟用，回傳復原碼</summary>
		public async Task<IReadOnlyList<string>> EnableAsync(ApplicationUser user, string? code)
		{
			if (user.TwoFactorEnabled) throw new UserFacingException("兩步驟驗證已經啟用");
			await _guard.RequireAsync(user, () => IsAuthenticatorCodeAsync(user, Clean(code)), "驗證碼不正確。請確認手機的時間是自動設定，再輸入目前顯示的 6 位數字");

			// 沒有復原碼就不能算啟用，手機遺失時會登不進來
			var recoveryCodes = await _app.InTransactionAsync(async () =>
			{
				AccountEditor.Ensure(await _users.SetTwoFactorEnabledAsync(user, true));
				return await NewRecoveryCodesAsync(user);
			});
			_logger.LogInformation("帳號 {UserNumberId} 啟用兩步驟驗證", user.UserNumberId);
			return recoveryCodes;
		}

		/// <summary>換一批復原碼，舊的全部失效</summary>
		public async Task<IReadOnlyList<string>> RenewRecoveryCodesAsync(ApplicationUser user, string? password)
		{
			if (!user.TwoFactorEnabled) throw new UserFacingException("兩步驟驗證沒有啟用");
			await _guard.RequirePasswordAsync(user, password);
			var recoveryCodes = await NewRecoveryCodesAsync(user);
			_logger.LogInformation("帳號 {UserNumberId} 重新產生復原碼", user.UserNumberId);
			return recoveryCodes;
		}

		private async Task<List<string>> NewRecoveryCodesAsync(ApplicationUser user)
			=> (await _users.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodeCount))!.ToList();

		public async Task DisableAsync(ApplicationUser user, string? code)
		{
			if (!user.TwoFactorEnabled) throw new UserFacingException("兩步驟驗證沒有啟用");
			await RequireCodeAsync(user, code);
			AccountEditor.Ensure(await _users.SetTwoFactorEnabledAsync(user, false));
			AccountEditor.Ensure(await _users.ResetAuthenticatorKeyAsync(user));
			_logger.LogInformation("帳號 {UserNumberId} 停用兩步驟驗證", user.UserNumberId);
		}

		/// <summary>檢查驗證器的 6 位數字，或是復原碼（用過就失效）</summary>
		public Task RequireCodeAsync(ApplicationUser user, string? code)
			=> _guard.RequireAsync(user, async () =>
			{
				var text = Clean(code);
				if (text.Length == 6 && text.All(char.IsAsciiDigit)) return await IsAuthenticatorCodeAsync(user, text);
				return (await _users.RedeemTwoFactorRecoveryCodeAsync(user, AsRecoveryCode(code))).Succeeded;
			}, "驗證碼不正確，請輸入驗證器目前的 6 位數字，或一組沒用過的復原碼");

		/// <summary>使用者打的復原碼整理成產生時的樣子：大寫，10 個字、中間一個連字號。前後台的復原碼輸入都用這一個</summary>
		public static string AsRecoveryCode(string? code)
		{
			var text = Clean(code);
			return text.Length == 10 ? $"{text[..5]}-{text[5..]}" : text;
		}

		private Task<bool> IsAuthenticatorCodeAsync(ApplicationUser user, string code)
			=> _users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code);

		private static string Clean(string? code) => (code ?? "").Replace(" ", "").Replace("-", "").ToUpperInvariant();
	}
}
