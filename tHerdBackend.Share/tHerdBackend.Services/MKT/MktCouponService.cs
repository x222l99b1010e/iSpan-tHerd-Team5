using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Services.MKT
{
    public class MktCouponService : IMktCouponService
    {
        private readonly tHerdDBContext _db;

        public MktCouponService(tHerdDBContext db)
        {
            _db = db;
        }

        public List<MktCouponDto> GetAllActiveCoupons()
        {
            return _db.MktCoupons
                .Where(c => c.IsActive && c.LeftQty > 0)
                .OrderByDescending(c => c.CreatedDate)
                .Select(c => new MktCouponDto
                {
                    CouponId = c.CouponId,
                    CampaignId = c.CampaignId,
                    RuleId = c.RuleId,
                    CouponName = c.CouponName,
                    CouponCode = c.CouponCode,
                    Status = c.Status,
                    StartDate = c.StartDate,
                    EndDate = c.EndDate,
                    DiscountAmount = c.DiscountAmount,
                    DiscountPercent = c.DiscountPercent,
                    TotQty = c.TotQty,
                    LeftQty = c.LeftQty,
                    UserLimit = c.UserLimit,
                    ValidHours = c.ValidHours,
                    IsActive = c.IsActive,
                    Creator = c.Creator,
                    CreatedDate = c.CreatedDate
                })
                .ToList();
        }

        // 有領取資格限制的券（規則和前台 CouponList.vue 的篩選一致，以後端為準）
        private const string BirthdayCouponName = "會員生日禮優惠";
        private const string SilverRankCouponName = "(白銀)會員分級優惠券";
        private const string GoldRankCouponName = "(黃金)會員分級優惠券";
        private const string GameCouponCodePrefix = "GAME";

        private static DateTime TaiwanNow()
            => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Taipei Standard Time");

        public string? ReceiveCoupon(int couponId, int memberId)
        {
            // 1️⃣ 檢查優惠券是否存在且啟用
            var coupon = _db.MktCoupons.FirstOrDefault(c => c.CouponId == couponId && c.IsActive);
            if (coupon == null) return "優惠券不存在或已停用";

            // 2️⃣ 剩餘數量不足
            if (coupon.LeftQty <= 0) return "優惠券已被領完";

            // 3️⃣ 檢查會員是否已領取過、或達上限
            var receiveCount = _db.UserCouponWallets
                .Count(w => w.CouponId == couponId && w.UserNumberId == memberId);
            if (receiveCount >= coupon.UserLimit)
                return "已達此優惠券領取上限";

            // 4️⃣ 生日券、會員等級券、遊戲獎勵券要符合資格
            var notEligible = CheckEligibility(coupon, memberId);
            if (notEligible != null) return notEligible;

            // 5️⃣ 建立領券紀錄
            var wallet = new UserCouponWallet
            {
                CouponId = coupon.CouponId,
                UserNumberId = memberId,
                ClaimedDate = DateTime.Now,
                Status = "unuse"
            };

            _db.UserCouponWallets.Add(wallet);

            // 6️⃣ 扣除剩餘數量
            coupon.LeftQty -= 1;

            // 7️⃣ 寫入資料庫
            _db.SaveChanges();
            return null;
        }

        // 沒有限制的券回 null；不符合資格回原因
        private string? CheckEligibility(MktCoupon coupon, int memberId)
        {
            var name = coupon.CouponName ?? string.Empty;
            var isBirthday = name == BirthdayCouponName;
            var isSilver = name.Contains(SilverRankCouponName);
            var isGold = name.Contains(GoldRankCouponName);
            var isGame = (coupon.CouponCode ?? string.Empty).StartsWith(GameCouponCodePrefix, StringComparison.OrdinalIgnoreCase);
            if (!isBirthday && !isSilver && !isGold && !isGame) return null;

            var member = _db.AspNetUsers
                .Where(u => u.UserNumberId == memberId)
                .Select(u => new { u.BirthDate, u.MemberRankId })
                .FirstOrDefault();
            if (member == null) return "找不到會員資料";

            var today = TaiwanNow().Date;

            // 生日券：生日當月才能領
            if (isBirthday && (member.BirthDate == null || member.BirthDate.Value.Month != today.Month))
                return "生日券只限生日當月領取";

            // 會員等級券：一般會員不能領白銀、黃金；白銀會員不能領黃金；黃金會員不能領白銀
            if (isSilver && (member.MemberRankId == "MR001" || member.MemberRankId == "MR003"))
                return "此優惠券不適用您的會員等級";
            if (isGold && (member.MemberRankId == "MR001" || member.MemberRankId == "MR002"))
                return "此優惠券不適用您的會員等級";

            // 遊戲獎勵券：今天要玩過翻牌遊戲，而且只能領和分數相符的那一張
            if (isGame)
            {
                var todayDate = DateOnly.FromDateTime(today);
                var score = _db.MktGameRecords
                    .Where(r => r.UserNumberId == memberId && r.PlayedDate == todayDate)
                    .Select(r => (int?)r.Score)
                    .FirstOrDefault();
                if (score == null) return "請先完成今天的翻牌遊戲";

                var normalizedName = name.Replace('（', '(').Replace('）', ')');
                if (!normalizedName.Contains($"翻牌遊戲獎勵({score}分)"))
                    return "遊戲獎勵券只能領取和今天分數相符的那一張";
            }

            return null;
        }

        public List<MktCouponDto> GetAllActiveCouponsWithMemberStatus(int memberId)
        {
            var today = DateTime.Now;

            var coupons = _db.MktCoupons
                .Where(c =>
                    c.IsActive &&
                    c.LeftQty > 0 &&
                    c.StartDate <= today &&
                    (c.EndDate == null || c.EndDate >= today)
                )
                .Select(c => new MktCouponDto
                {
                    CouponId = c.CouponId,
                    CampaignId = c.CampaignId,
                    RuleId = c.RuleId,
                    CouponName = c.CouponName,
                    CouponCode = c.CouponCode,
                    Status = c.Status,
                    StartDate = c.StartDate,
                    EndDate = c.EndDate,
                    DiscountAmount = c.DiscountAmount,
                    DiscountPercent = c.DiscountPercent,
                    TotQty = c.TotQty,
                    LeftQty = c.LeftQty,
                    UserLimit = c.UserLimit,
                    ValidHours = c.ValidHours,
                    IsActive = c.IsActive,
                    Creator = c.Creator,
                    CreatedDate = c.CreatedDate,
                    // ✅ 加入判斷會員是否已領取
                    IsReceived = _db.UserCouponWallets
                        .Any(w => w.CouponId == c.CouponId && w.UserNumberId == memberId)
                })
                .OrderByDescending(c => c.CreatedDate)
                .ToList();

            return coupons;
        }


    }
}
