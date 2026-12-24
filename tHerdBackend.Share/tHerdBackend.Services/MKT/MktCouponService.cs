using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.MKT
{
	public class MktCouponService : IMktCouponService
	{
		private const int PageSize = 10;
		private const string ActiveStatus = "pActive";

		private const string BirthdayName = "會員生日禮優惠";
		private const string NewCustomerName = "新客優惠";
		private const string SilverName = "(白銀)會員分級優惠券";
		private const string GoldName = "(黃金)會員分級優惠券";
		private const string GameCodePrefix = "GAME";
		private const string InviteCode = "INV800";

		// 鑽石會員兩種分級券都可以領
		private const string DiamondRank = "MR004";
		private static readonly string[] SilverRanks = ["MR002", DiamondRank];
		private static readonly string[] GoldRanks = ["MR003", DiamondRank];

		private readonly tHerdDBContext _db;

		public MktCouponService(tHerdDBContext db) => _db = db;

		#region 領取資格

		/// <summary>有領取資格的券，靠名稱或優惠碼辨識</summary>
		private enum CouponKind { Normal, Birthday, NewCustomer, Silver, Gold, Game, Invite }

		private static CouponKind KindOf(string? name, string? code)
		{
			name = Normalize(name);
			if (name == BirthdayName) return CouponKind.Birthday;
			if (name == NewCustomerName) return CouponKind.NewCustomer;
			if (name.Contains(SilverName)) return CouponKind.Silver;
			if (name.Contains(GoldName)) return CouponKind.Gold;
			if (code?.StartsWith(GameCodePrefix, StringComparison.OrdinalIgnoreCase) == true) return CouponKind.Game;
			return string.Equals(code, InviteCode, StringComparison.OrdinalIgnoreCase) ? CouponKind.Invite : CouponKind.Normal;
		}

		// 後台輸入的括號有全形也有半形
		private static string Normalize(string? name) => (name ?? "").Replace('（', '(').Replace('）', ')');

		/// <summary>後台新增、修改優惠券時，擋下一般券誤用保留的名稱與優惠碼，以及特殊券被改名或改代碼</summary>
		public static bool IsReserved(string? couponName, string? couponCode) => KindOf(couponName, couponCode) != CouponKind.Normal;

		/// <summary>是不是翻牌遊戲這個分數的獎勵券</summary>
		public static bool IsGameReward(string? name, string? code, int score)
			=> KindOf(name, code) == CouponKind.Game && Normalize(name).Contains($"翻牌遊戲獎勵({score}分)");

		private sealed record Member(DateTime? BirthDate, bool HasOrdered, string? RankId, bool IsInvited, int? TodayScore);

		private async Task<Member> LoadMemberAsync(int userNumberId, CancellationToken ct)
		{
			var today = DateOnly.FromDateTime(TaiwanTime.Today);
			return await _db.AspNetUsers.Where(u => u.UserNumberId == userNumberId)
				.Select(u => new Member(
					u.BirthDate,
					// 還沒付款的訂單也算，取消的不算
					_db.OrdOrders.Any(o => o.UserNumberId == userNumberId && o.OrderStatusId != OrderStatuses.Cancelled),
					u.MemberRankId,
					u.UsedReferralCode != null && u.UsedReferralCode != "" && _db.AspNetUsers.Any(i => i.ReferralCode == u.UsedReferralCode && i.Id != u.Id),
					_db.MktGameRecords.Where(r => r.UserNumberId == userNumberId && r.PlayedDate == today).Select(r => (int?)r.Score).FirstOrDefault()))
				.FirstOrDefaultAsync(ct)
				?? throw new UserFacingException("找不到會員資料");
		}

		/// <summary>不能領的原因；沒有限制或符合資格時是 null。清單與領取都用這一支</summary>
		private static string? WhyNotEligible(string name, string code, Member member) => KindOf(name, code) switch
		{
			CouponKind.Birthday when member.BirthDate?.Month != TaiwanTime.Today.Month => "生日券只限生日當月領取",
			CouponKind.NewCustomer when member.HasOrdered => "新客優惠只給第一次購物的會員，您的帳號已經有訂單",
			CouponKind.Silver when !SilverRanks.Contains(member.RankId) => "這張優惠券只給白銀會員",
			CouponKind.Gold when !GoldRanks.Contains(member.RankId) => "這張優惠券只給黃金會員",
			CouponKind.Invite when !member.IsInvited => "註冊時填過推薦碼的會員才能領這張券",
			CouponKind.Game when member.TodayScore == null => "請先完成今天的翻牌遊戲",
			CouponKind.Game when !IsGameReward(name, code, member.TodayScore.Value) => "這張券和今天的遊戲分數不同",
			_ => null
		};

		/// <summary>已經領到上限的原因；還可以領時是 null。生日券每年重新算，其他的券領過就算。觸發程序 TRG_CouponWallet_Insert 有同樣的規則</summary>
		private static string? WhyLimitReached(MktCoupon coupon, IReadOnlyCollection<DateTime> claimed)
		{
			if (KindOf(coupon.CouponName, coupon.CouponCode) == CouponKind.Birthday)
				return claimed.Count(d => d.Year == TaiwanTime.Today.Year) >= coupon.UserLimit ? "今年的生日券您已經領過了" : null;
			return claimed.Count >= coupon.UserLimit ? "這張優惠券您已經領過了" : null;
		}

		#endregion

		#region 領券

		public async Task<List<MemberCouponDto>> GetClaimableAsync(int userNumberId, CancellationToken ct = default)
		{
			var now = TaiwanTime.Now;
			var member = await LoadMemberAsync(userNumberId, ct);
			var coupons = await _db.MktCoupons.AsNoTracking()
				.Where(c => c.IsActive && c.Status == ActiveStatus && c.LeftQty > 0 && c.StartDate <= now && (c.EndDate == null || c.EndDate >= now))
				.OrderByDescending(c => c.CreatedDate).ThenByDescending(c => c.CouponId)
				.Select(c => new
				{
					Row = c,
					Condition = c.Rule.DefaultCondition,
					Claimed = _db.UserCouponWallets.Where(w => w.CouponId == c.CouponId && w.UserNumberId == userNumberId).Select(w => w.ClaimedDate).ToList()
				})
				.ToListAsync(ct);
			return coupons
				.Where(c => WhyNotEligible(c.Row.CouponName, c.Row.CouponCode, member) == null)
				.Select(c => Fill(new MemberCouponDto(), c.Row, c.Condition, WhyLimitReached(c.Row, c.Claimed) != null))
				.OrderBy(c => c.IsReceived)
				.ToList();
		}

		private static T Fill<T>(T dto, MktCoupon coupon, string? condition, bool isReceived) where T : MemberCouponDto
		{
			dto.CouponId = coupon.CouponId;
			dto.CouponName = coupon.CouponName;
			dto.CouponCode = coupon.CouponCode;
			dto.DiscountAmount = coupon.DiscountAmount;
			dto.DiscountPercent = coupon.DiscountPercent;
			dto.Threshold = MktPromotionService.Threshold(condition) ?? 0;
			dto.EndDate = coupon.EndDate;
			dto.ValidHours = coupon.ValidHours;
			dto.IsReceived = isReceived;
			return dto;
		}

		public Task<string> ClaimAsync(int userNumberId, int couponId, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				// 鎖住這張券，同時有人領時依序檢查剩餘數量與領取上限
				var coupon = await _db.MktCoupons.FromSql($"SELECT * FROM MKT_Coupon WITH (UPDLOCK) WHERE CouponId = {couponId}").AsNoTracking().FirstOrDefaultAsync(ct);
				var now = TaiwanTime.Now;
				if (coupon is not { IsActive: true, Status: ActiveStatus }) throw new UserFacingException("這張優惠券已經停用");
				if (coupon.StartDate > now) throw new UserFacingException("這張優惠券還沒開放領取");
				if (coupon.EndDate < now) throw new UserFacingException("這張優惠券已經過期");
				if (WhyNotEligible(coupon.CouponName, coupon.CouponCode, await LoadMemberAsync(userNumberId, ct)) is { } reason) throw new UserFacingException(reason);
				var claimed = await _db.UserCouponWallets.Where(w => w.CouponId == couponId && w.UserNumberId == userNumberId).Select(w => w.ClaimedDate).ToListAsync(ct);
				if (WhyLimitReached(coupon, claimed) is { } limit) throw new UserFacingException(limit);
				if (coupon.LeftQty <= 0) throw new UserFacingException("這張優惠券已經被領完");

				// 剩餘數量由資料庫觸發程序 TRG_CouponWallet_Insert 扣
				_db.UserCouponWallets.Add(new UserCouponWallet { CouponId = couponId, UserNumberId = userNumberId, ClaimedDate = now, Status = WalletCoupons.Unused });
				await _db.SaveChangesAsync(ct);
				return coupon.CouponName;
			}, ct);

		public async Task<string> ClaimInviteAsync(int userNumberId, CancellationToken ct = default)
		{
			var couponId = await _db.MktCoupons.Where(c => c.CouponCode == InviteCode).Select(c => (int?)c.CouponId).FirstOrDefaultAsync(ct)
				?? throw new UserFacingException("推薦碼的優惠券目前沒有開放");
			return await ClaimAsync(userNumberId, couponId, ct);
		}

		#endregion

		#region 券夾

		public async Task<WalletPageDto> GetWalletAsync(int userNumberId, string? state, int page, CancellationToken ct = default)
		{
			var wallet = _db.WalletCouponsOf(userNumberId, TaiwanTime.Now).AsNoTracking();
			var used = wallet.Where(x => x.Wallet.Status != WalletCoupons.Unused || x.Wallet.UsedDate != null);
			var usable = wallet.Where(x => x.IsUsable);
			var expired = wallet.Where(x => x.Wallet.Status == WalletCoupons.Unused && x.Wallet.UsedDate == null && !x.IsUsable);

			var counts = new Dictionary<string, int>
			{
				[WalletStates.Usable] = await usable.CountAsync(ct),
				[WalletStates.Used] = await used.CountAsync(ct),
				[WalletStates.Expired] = await expired.CountAsync(ct)
			};
			var (rows, total) = state switch
			{
				WalletStates.Usable => (usable, counts[WalletStates.Usable]),
				WalletStates.Used => (used, counts[WalletStates.Used]),
				WalletStates.Expired => (expired, counts[WalletStates.Expired]),
				_ => (wallet, counts.Values.Sum())
			};
			page = Paging.Clamp(page, total, PageSize);
			var items = await rows.OrderByDescending(x => x.Wallet.ClaimedDate).ThenByDescending(x => x.Wallet.CouponWalletId)
				.Skip((page - 1) * PageSize).Take(PageSize)
				.Select(x => new { x.Wallet, x.Coupon, x.IsUsable, Condition = x.Coupon.Rule.DefaultCondition })
				.ToListAsync(ct);

			return new WalletPageDto(items.Select(x =>
			{
				var dto = Fill(new WalletCouponDto(), x.Coupon, x.Condition, true);
				dto.CouponWalletId = x.Wallet.CouponWalletId;
				dto.UsedDate = x.Wallet.UsedDate;
				dto.ExpireDate = ExpireDate(x.Coupon, x.Wallet.ClaimedDate);
				dto.State = x.IsUsable ? WalletStates.Usable
					: x.Wallet.Status != WalletCoupons.Unused || x.Wallet.UsedDate != null ? WalletStates.Used
					: WalletStates.Expired;
				return dto;
			}), total, page, PageSize)
			{ Counts = counts };
		}

		private static DateTime? ExpireDate(MktCoupon coupon, DateTime claimed)
		{
			if (coupon.ValidHours <= 0) return coupon.EndDate;
			var hoursUp = claimed.AddHours(coupon.ValidHours);
			return coupon.EndDate < hoursUp ? coupon.EndDate : hoursUp;
		}

		#endregion
	}
}
