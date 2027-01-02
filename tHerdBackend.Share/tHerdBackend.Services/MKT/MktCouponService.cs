using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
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

		private const string BirthdayName = "會員生日禮優惠";
		private const string NewCustomerName = "新客優惠";
		private const string GameCodePrefix = "GAME";
		private const string InviteCode = "INV800";

		private readonly tHerdDBContext _db;
		private readonly ILogger<MktCouponService> _logger;

		public MktCouponService(tHerdDBContext db, ILogger<MktCouponService> logger)
		{
			_db = db;
			_logger = logger;
		}

		#region 領取資格

		/// <summary>有領取資格的券，靠名稱或優惠碼辨識</summary>
		private enum CouponKind { Normal, Birthday, NewCustomer, Game, Invite }

		private static CouponKind KindOf(string? name, string? code)
		{
			name = Normalize(name);
			if (name == BirthdayName) return CouponKind.Birthday;
			if (name == NewCustomerName) return CouponKind.NewCustomer;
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

		private sealed record Member(DateTime? BirthDate, bool HasOrdered, string? RankId, bool IsInvited, List<int> GameScores);

		private async Task<Member> LoadMemberAsync(int userNumberId, CancellationToken ct)
		{
			var now = TaiwanTime.Today;
			var today = DateOnly.FromDateTime(now);
			return await _db.AspNetUsers.Where(u => u.UserNumberId == userNumberId)
				.Select(u => new Member(
					u.BirthDate,
					// 還沒付款的訂單也算，取消的不算
					_db.OrdOrders.Any(o => o.UserNumberId == userNumberId && o.OrderStatusId != OrderStatuses.Cancelled),
					u.MemberRankId,
					u.UsedReferralCode != null && u.UsedReferralCode != "" && _db.AspNetUsers.Any(i => i.ReferralCode == u.UsedReferralCode && i.Id != u.Id),
					// 午夜前開始、午夜後才玩完的，成績算前一天，獎勵在玩完那一天都可以領
					_db.MktGameRecords.Where(r => r.UserNumberId == userNumberId && (r.PlayedDate == today || r.CreatedDate >= now)).Select(r => r.Score).ToList()))
				.FirstOrDefaultAsync(ct)
				?? throw new UserFacingException("找不到會員資料");
		}

		/// <summary>不能領的原因；沒有限制或符合資格時是 null。清單與領取都用這一支，coupon 要連同 MemberRanks 一起讀</summary>
		private static string? WhyNotEligible(MktCoupon coupon, Member member) => KindOf(coupon.CouponName, coupon.CouponCode) switch
		{
			_ when coupon.MemberRanks.Count > 0 && !coupon.MemberRanks.Any(r => r.MemberRankId == member.RankId) => $"這張優惠券只給{string.Join("、", RankNamesOf(coupon))}",
			CouponKind.Birthday when member.BirthDate?.Month != TaiwanTime.Today.Month => "生日券只限生日當月領取",
			CouponKind.NewCustomer when member.HasOrdered => "新客優惠只給第一次購物的會員，您的帳號已經有訂單",
			CouponKind.Invite when !member.IsInvited => "註冊時填過推薦碼的會員才能領這張券",
			CouponKind.Game when member.GameScores.Count == 0 => "請先完成今天的翻牌遊戲",
			CouponKind.Game when !member.GameScores.Exists(score => IsGameReward(coupon.CouponName, coupon.CouponCode, score)) => "這張券和今天的遊戲分數不同",
			_ => null
		};

		private static List<string> RankNamesOf(MktCoupon coupon) => coupon.MemberRanks.OrderBy(r => r.TotalSpentForUpgrade).Select(r => r.RankName).ToList();

		/// <summary>已經領到上限的原因；還可以領時是 null。每年重新計算的券只算今年領的。觸發程序 TRG_CouponWallet_Insert 有同樣的規則</summary>
		private static string? WhyLimitReached(MktCoupon coupon, IReadOnlyCollection<DateTime> claimed)
		{
			if (!coupon.IsYearly) return claimed.Count >= coupon.UserLimit ? "這張優惠券您已經領過了" : null;
			return claimed.Count(d => d.Year == TaiwanTime.Today.Year) >= coupon.UserLimit ? "這張優惠券您今年已經領過了，明年可以再領" : null;
		}

		#endregion

		#region 領券

		/// <summary>現在開放領取的券，連同限定的等級。不看還有沒有剩</summary>
		private IQueryable<MktCoupon> OpenCoupons(DateTime now)
			=> _db.MktCoupons.AsNoTracking().Include(c => c.MemberRanks)
				.Where(c => c.IsActive && c.Status == MktCodes.CouponActive && c.StartDate <= now && (c.EndDate == null || c.EndDate >= now));

		/// <summary>門檻讀不出來的券領不到，也不列出來</summary>
		private bool HasThreshold(MktCoupon coupon, string? condition)
		{
			if (MktPromotionService.Threshold(condition) != null) return true;
			_logger.LogWarning("優惠券 {CouponId} 的使用門檻「{Condition}」讀不出來，沒有列給會員", coupon.CouponId, condition);
			return false;
		}

		public async Task<List<MemberCouponDto>> GetClaimableAsync(int userNumberId, CancellationToken ct = default)
		{
			var member = await LoadMemberAsync(userNumberId, ct);
			// 已經領到上限的券被領完了也列出來，會員才看得到自己領過
			var coupons = await OpenCoupons(TaiwanTime.Now)
				.Where(c => c.LeftQty > 0 || _db.UserCouponWallets.Any(w => w.CouponId == c.CouponId && w.UserNumberId == userNumberId))
				.OrderByDescending(c => c.CreatedDate).ThenByDescending(c => c.CouponId)
				.Select(c => new
				{
					Row = c,
					Condition = c.Rule.DefaultCondition,
					Claimed = _db.UserCouponWallets.Where(w => w.CouponId == c.CouponId && w.UserNumberId == userNumberId).Select(w => w.ClaimedDate).ToList()
				})
				.ToListAsync(ct);
			return coupons
				.Where(c => WhyNotEligible(c.Row, member) == null && HasThreshold(c.Row, c.Condition))
				.Select(c => (c.Row, c.Condition, IsReceived: WhyLimitReached(c.Row, c.Claimed) != null))
				.Where(c => c.IsReceived || c.Row.LeftQty > 0)
				.Select(c => Fill(new MemberCouponDto(), c.Row, MktPromotionService.Threshold(c.Condition), c.IsReceived))
				.OrderBy(c => c.IsReceived)
				.ToList();
		}

		public async Task<List<RankOfferDto>> GetRankOffersAsync(CancellationToken ct = default)
		{
			var coupons = await OpenCoupons(TaiwanTime.Now)
				.Where(c => c.LeftQty > 0 && c.MemberRanks.Any())
				.OrderBy(c => c.CouponId)
				.Select(c => new { Row = c, Condition = c.Rule.DefaultCondition })
				.ToListAsync(ct);
			return coupons
				.Where(c => HasThreshold(c.Row, c.Condition))
				.Select(c => Fill(new RankOfferDto { RankIds = c.Row.MemberRanks.Select(r => r.MemberRankId).ToList() }, c.Row, MktPromotionService.Threshold(c.Condition), false))
				.ToList();
		}

		private static T Fill<T>(T dto, MktCoupon coupon, decimal? threshold, bool isReceived) where T : MemberCouponDto
		{
			dto.CouponId = coupon.CouponId;
			dto.CouponName = coupon.CouponName;
			dto.CouponCode = coupon.CouponCode;
			dto.DiscountAmount = coupon.DiscountAmount;
			dto.DiscountPercent = coupon.DiscountPercent;
			dto.Threshold = threshold ?? 0;
			dto.EndDate = coupon.EndDate;
			dto.ValidHours = coupon.ValidHours;
			dto.RankNames = RankNamesOf(coupon);
			dto.IsReceived = isReceived;
			return dto;
		}

		public Task<string> ClaimAsync(int userNumberId, int couponId, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				// 鎖住這張券，同時有人領時依序檢查剩餘數量與領取上限
				var coupon = await _db.MktCoupons.FromSql($"SELECT * FROM MKT_Coupon WITH (UPDLOCK) WHERE CouponId = {couponId}").Include(c => c.MemberRanks).Include(c => c.Rule).AsNoTracking().FirstOrDefaultAsync(ct);
				var now = TaiwanTime.Now;
				if (coupon is not { IsActive: true, Status: MktCodes.CouponActive }) throw new UserFacingException("這張優惠券已經停用");
				if (coupon.StartDate > now) throw new UserFacingException("這張優惠券還沒開放領取");
				if (coupon.EndDate < now) throw new UserFacingException("這張優惠券已經過期");
				if (WhyNotEligible(coupon, await LoadMemberAsync(userNumberId, ct)) is { } reason) throw new UserFacingException(reason);
				var claimed = await _db.UserCouponWallets.Where(w => w.CouponId == couponId && w.UserNumberId == userNumberId).Select(w => w.ClaimedDate).ToListAsync(ct);
				if (WhyLimitReached(coupon, claimed) is { } limit) throw new UserFacingException(limit);
				if (coupon.LeftQty <= 0) throw new UserFacingException("這張優惠券已經被領完");
				if (MktPromotionService.Threshold(coupon.Rule.DefaultCondition) is not { } threshold) throw new UserFacingException("這張優惠券設定有誤，請聯絡客服");

				// 折扣與門檻記下領取當時的，後台之後再改不影響已經領走的。剩餘數量由資料庫觸發程序 TRG_CouponWallet_Insert 扣
				_db.UserCouponWallets.Add(new UserCouponWallet
				{
					CouponId = couponId,
					UserNumberId = userNumberId,
					ClaimedDate = now,
					Status = WalletCoupons.Unused,
					DiscountAmount = coupon.DiscountAmount,
					DiscountPercent = coupon.DiscountPercent,
					Threshold = threshold
				});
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
			var now = TaiwanTime.Now;
			var wallet = _db.WalletCouponsOf(userNumberId, now).AsNoTracking();
			var used = wallet.Where(x => x.Wallet.Status != WalletCoupons.Unused || x.Wallet.UsedDate != null);
			var usable = wallet.Where(x => x.IsUsable);
			var unused = wallet.Where(x => x.Wallet.Status == WalletCoupons.Unused && x.Wallet.UsedDate == null && !x.IsUsable);
			// 開始日被往後改的券：還沒到開始日，而且到開始日那時還在期限內
			var upcoming = unused.Where(x => x.Coupon.IsActive && x.Coupon.Status == MktCodes.CouponActive && x.Coupon.StartDate > now
				&& (x.Coupon.EndDate == null || x.Coupon.EndDate > x.Coupon.StartDate)
				&& (x.Coupon.ValidHours <= 0 || x.Wallet.ClaimedDate.AddHours(x.Coupon.ValidHours) > x.Coupon.StartDate));
			var expired = unused.Where(x => !upcoming.Any(u => u.Wallet.CouponWalletId == x.Wallet.CouponWalletId));

			var counts = new Dictionary<string, int>
			{
				[WalletStates.Usable] = await usable.CountAsync(ct),
				[WalletStates.Used] = await used.CountAsync(ct),
				[WalletStates.Upcoming] = await upcoming.CountAsync(ct),
				[WalletStates.Expired] = await expired.CountAsync(ct)
			};
			var (rows, total) = state switch
			{
				WalletStates.Usable => (usable, counts[WalletStates.Usable]),
				WalletStates.Used => (used, counts[WalletStates.Used]),
				WalletStates.Upcoming => (upcoming, counts[WalletStates.Upcoming]),
				WalletStates.Expired => (expired, counts[WalletStates.Expired]),
				_ => (wallet, counts.Values.Sum())
			};
			page = Paging.Clamp(page, total, PageSize);
			var items = await rows.OrderByDescending(x => x.Wallet.ClaimedDate).ThenByDescending(x => x.Wallet.CouponWalletId)
				.Skip((page - 1) * PageSize).Take(PageSize)
				.Select(x => new { x.Wallet, x.Coupon, x.IsUsable })
				.ToListAsync(ct);
			var ids = items.Select(x => x.Wallet.CouponWalletId).ToList();
			var notStarted = (await upcoming.Where(x => ids.Contains(x.Wallet.CouponWalletId)).Select(x => x.Wallet.CouponWalletId).ToListAsync(ct)).ToHashSet();

			return new WalletPageDto(items.Select(x =>
			{
				var dto = Fill(new WalletCouponDto(), x.Coupon, x.Wallet.Threshold, true);
				dto.DiscountAmount = x.Wallet.DiscountAmount;
				dto.DiscountPercent = x.Wallet.DiscountPercent;
				dto.CouponWalletId = x.Wallet.CouponWalletId;
				dto.UsedDate = x.Wallet.UsedDate;
				dto.ExpireDate = x.Coupon.ExpireDate(x.Wallet.ClaimedDate);
				dto.StartDate = x.Coupon.StartDate;
				dto.State = x.IsUsable ? WalletStates.Usable
					: x.Wallet.Status != WalletCoupons.Unused || x.Wallet.UsedDate != null ? WalletStates.Used
					: notStarted.Contains(x.Wallet.CouponWalletId) ? WalletStates.Upcoming
					: WalletStates.Expired;
				dto.IsDisabled = dto.State == WalletStates.Expired && x.Coupon.IsStopped() && !(dto.ExpireDate < now);
				return dto;
			}), total, page, PageSize)
			{ Counts = counts };
		}

		#endregion
	}
}
