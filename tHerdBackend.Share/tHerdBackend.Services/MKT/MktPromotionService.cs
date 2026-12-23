using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.MKT
{
	public class MktPromotionService : IMktPromotionService
	{
		private const int MaxWalletCoupons = 500;

		private readonly tHerdDBContext _db;
		private readonly ILogger<MktPromotionService> _logger;

		public MktPromotionService(tHerdDBContext db, ILogger<MktPromotionService> logger)
		{
			_db = db;
			_logger = logger;
		}

		public async Task<List<CouponOfferDto>> GetOffersAsync(int userNumberId, decimal subtotal, CancellationToken ct = default)
		{
			var rows = await _db.WalletCouponsOf(userNumberId, TaiwanTime.Now).AsNoTracking()
				.Where(x => x.IsUsable)
				.OrderBy(x => x.Wallet.ClaimedDate).ThenBy(x => x.Wallet.CouponWalletId)
				.Take(MaxWalletCoupons)
				.Select(x => new
				{
					x.Wallet.CouponWalletId,
					x.Coupon.CouponId,
					x.Coupon.CouponCode,
					x.Coupon.CouponName,
					x.Coupon.DiscountAmount,
					x.Coupon.DiscountPercent,
					Condition = _db.MktCouponRules.Where(r => r.RuleId == x.Coupon.RuleId).Select(r => r.DefaultCondition).FirstOrDefault()
				})
				.ToListAsync(ct);

			var offers = new List<CouponOfferDto>();
			// 同一種券有好幾張時先用最早領的，它最先過期
			foreach (var row in rows.DistinctBy(r => r.CouponId))
			{
				var threshold = Threshold(row.Condition);
				var discount = threshold == null ? 0 : Discount(row.DiscountAmount, row.DiscountPercent, Math.Max(subtotal, threshold.Value));
				if (discount <= 0)
				{
					_logger.LogWarning("優惠券 {CouponId} 的門檻或折扣設定有誤，會員無法使用", row.CouponId);
					continue;
				}
				offers.Add(new CouponOfferDto
				{
					CouponWalletId = row.CouponWalletId,
					CouponId = row.CouponId,
					CouponCode = row.CouponCode,
					CouponName = row.CouponName,
					Threshold = threshold!.Value,
					Gap = Math.Max(threshold.Value - subtotal, 0),
					DiscountAmount = discount
				});
			}
			return offers.OrderBy(o => o.Gap).ThenByDescending(o => o.DiscountAmount).ThenBy(o => o.CouponWalletId).ToList();
		}

		public async Task<string> ExplainAsync(int userNumberId, string couponCode, CancellationToken ct = default)
		{
			var now = TaiwanTime.Now;
			var owned = await _db.WalletCouponsOf(userNumberId, now).AsNoTracking()
				.Where(x => x.Coupon.CouponCode == couponCode)
				.OrderByDescending(x => x.Wallet.CouponWalletId)
				.Select(x => new { x.IsUsable, x.Wallet.Status, x.Wallet.UsedDate, x.Coupon.IsActive, CouponStatus = x.Coupon.Status, x.Coupon.StartDate })
				.Take(MaxWalletCoupons)
				.ToListAsync(ct);

			if (owned.Count == 0) return "您的券夾裡沒有這張優惠券";
			if (owned.Any(x => x.IsUsable)) return "這張優惠券設定有誤，請聯絡客服";
			var unused = owned.Where(x => x.Status == WalletCoupons.Unused && x.UsedDate == null).ToList();
			if (unused.Count == 0) return "這張優惠券已經使用過";
			var first = unused[0];
			if (!first.IsActive || first.CouponStatus != "pActive") return "這張優惠券已經停用";
			return first.StartDate > now ? $"這張優惠券 {first.StartDate:yyyy/MM/dd HH:mm} 才開始" : "這張優惠券已經過期";
		}

		// 沒填當作沒有門檻；不是數字或是負數代表設定錯誤，回傳 null
		internal static decimal? Threshold(string? condition)
			=> string.IsNullOrWhiteSpace(condition) ? 0
				: decimal.TryParse(condition.Trim(), out var value) && value >= 0 ? value : null;

		/// <summary>有折扣金額用金額，沒有就用百分比（折掉小計的百分之幾），最多折到小計為止</summary>
		private static decimal Discount(decimal? amount, decimal? percent, decimal subtotal)
		{
			var discount = amount is > 0 ? amount.Value
				: percent is > 0 and <= 100 ? Math.Round(subtotal * percent.Value / 100m, 0, MidpointRounding.AwayFromZero)
				: 0;
			return Math.Min(discount, subtotal);
		}
	}
}
