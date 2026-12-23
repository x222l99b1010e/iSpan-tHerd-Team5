using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	/// <summary>
	/// 會員刪除自己的帳戶：停用並清掉個人資料，不能復原。訂單、退換貨、工單與評價是交易和服務的紀錄，
	/// 保留下來，但看不出是誰（訂單上的收件資料除外，出貨與發票要用）
	/// </summary>
	public class MemberDeletionService
	{
		private readonly ApplicationDbContext _app;
		private readonly tHerdDBContext _db;
		private readonly UserManager<ApplicationUser> _users;
		private readonly LockoutGuard _guard;
		private readonly TwoFactorService _twoFactor;
		private readonly MemberProfileService _profiles;
		private readonly IRefreshTokenService _refreshTokens;
		private readonly ILogger<MemberDeletionService> _logger;

		public MemberDeletionService(ApplicationDbContext app, tHerdDBContext db, UserManager<ApplicationUser> users, LockoutGuard guard,
			TwoFactorService twoFactor, MemberProfileService profiles, IRefreshTokenService refreshTokens, ILogger<MemberDeletionService> logger)
		{
			_app = app;
			_db = db;
			_users = users;
			_guard = guard;
			_twoFactor = twoFactor;
			_profiles = profiles;
			_refreshTokens = refreshTokens;
			_logger = logger;
		}

		public async Task DeleteAsync(ApplicationUser user, DeleteAccountDto form, CancellationToken ct = default)
		{
			if (RoleNames.IsStaff(await _users.GetRolesAsync(user))) throw new UserFacingException("這是後台人員的帳號，請洽管理員處理");
			await EnsureNothingOpenAsync(user.UserNumberId, ct);
			await _guard.RequirePasswordAsync(user, form.Password);
			if (user.TwoFactorEnabled) await _twoFactor.RequireCodeAsync(user, form.Code);

			var number = user.UserNumberId;
			await _app.InTransactionAsync(_db, async () =>
			{
				await ClearBelongingsAsync(number, ct);
				await AnonymizeAsync(user, ct);
				await _refreshTokens.RevokeAllForUserAsync(user.Id, "account deleted by member");
				return true;
			}, ct);
			_logger.LogInformation("會員 {UserNumberId} 刪除了自己的帳戶", number);
		}

		// 沒付款的訂單不會出貨，可以放著；其他還在走流程的要先結束，不然沒有人可以聯絡
		private async Task EnsureNothingOpenAsync(int userNumberId, CancellationToken ct)
		{
			var orders = await _db.OrdOrders.CountAsync(o => o.UserNumberId == userNumberId
				&& o.OrderStatusId != OrderStatuses.Completed && o.OrderStatusId != OrderStatuses.Cancelled
				&& !(o.OrderStatusId == OrderStatuses.Pending && (o.PaymentStatus == PaymentStatuses.Pending || o.PaymentStatus == PaymentStatuses.Failed)), ct);
			if (orders > 0) throw new UserFacingException($"還有 {orders} 筆訂單沒有完成，請等訂單完成或取消後再刪除帳戶");

			var returns = await _db.OrdReturnRequests.CountAsync(r => r.Order.UserNumberId == userNumberId && ReturnStatuses.InProcess.Contains(r.Status), ct);
			if (returns > 0) throw new UserFacingException($"還有 {returns} 筆退換貨在處理，請等處理完再刪除帳戶");
		}

		private async Task ClearBelongingsAsync(int userNumberId, CancellationToken ct)
		{
			await _db.OrdShoppingCartItems.Where(i => i.Cart.UserNumberId == userNumberId).ExecuteDeleteAsync(ct);
			await _db.OrdShoppingCarts.Where(c => c.UserNumberId == userNumberId).ExecuteDeleteAsync(ct);
			await _db.ProdProductFavorites.Where(f => f.UserNumberId == userNumberId).ExecuteDeleteAsync(ct);
			await _db.SupBrandFavorites.Where(f => f.UserNumberId == userNumberId).ExecuteDeleteAsync(ct);
			await _db.UserNotifications.Where(n => n.UserNumberId == userNumberId).ExecuteDeleteAsync(ct);
			await _db.UserNotificationHistories.Where(n => n.UserNumberId == userNumberId).ExecuteDeleteAsync(ct);
			await _db.UserCreditCardInfos.Where(c => c.PaymentMethod.UserNumberId == userNumberId).ExecuteDeleteAsync(ct);
			await _db.UserMemberPaymentMethods.Where(m => m.UserNumberId == userNumberId).ExecuteDeleteAsync(ct);
			await _db.CsTickets.Where(t => t.UserId == userNumberId).ExecuteUpdateAsync(set => set.SetProperty(t => t.Email, (string?)null), ct);
		}

		private async Task AnonymizeAsync(ApplicationUser user, CancellationToken ct)
		{
			var avatarId = user.ImgId;
			await _app.UserLogins.Where(l => l.UserId == user.Id).ExecuteDeleteAsync(ct);

			user.Email = UserProfileRules.DeletedEmail(user.UserNumberId);
			user.UserName = user.Email;
			user.LastName = UserProfileRules.DeletedLastName;
			user.FirstName = UserProfileRules.DeletedFirstName;
			user.PhoneNumber = null;
			user.Address = null;
			user.BirthDate = null;
			user.Gender = UserProfileRules.DefaultGender;
			user.ImgId = null;
			user.PasswordHash = null;
			user.TwoFactorEnabled = false;
			user.IsActive = false;
			user.RevisedDate = TaiwanTime.Now;
			AccountEditor.Ensure(await _users.UpdateSecurityStampAsync(user));

			// 驗證器金鑰與復原碼。上面存檔時可能剛用掉一組復原碼，所以最後才刪
			await _app.UserTokens.Where(t => t.UserId == user.Id).ExecuteDeleteAsync(ct);
			await _profiles.DropAvatarFileAsync(avatarId);
		}
	}
}
