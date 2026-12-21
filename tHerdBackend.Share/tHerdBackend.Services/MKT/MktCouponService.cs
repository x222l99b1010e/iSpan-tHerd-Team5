using tHerdBackend.Core.Utilities;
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

        /// <summary>
        /// 名稱或代碼會被系統當成特殊券（生日禮、會員分級、翻牌遊戲獎勵）辨識。
        /// 後台新增、修改優惠券時用這個擋下一般券誤用，以及特殊券被改名或改代碼。
        /// </summary>
        public static bool IsReserved(string? couponName, string? couponCode)
        {
            var name = couponName ?? string.Empty;
            return name == BirthdayCouponName
                || name.Contains(SilverRankCouponName)
                || name.Contains(GoldRankCouponName)
                || (couponCode ?? string.Empty).StartsWith(GameCouponCodePrefix, StringComparison.OrdinalIgnoreCase);
        }

        private static DateTime TaiwanNow()
            => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Taipei Standard Time");

        public string? ReceiveCoupon(int couponId, int memberId)
        {
            // 1️⃣ 先檢查券本身能不能領（和資料庫觸發程序 TRG_CouponWallet_Insert 的條件一致，先擋下來才能回中文訊息）
            var coupon = _db.MktCoupons.AsNoTracking().FirstOrDefault(c => c.CouponId == couponId && c.IsActive);
            if (coupon == null) return "優惠券不存在或已停用";
            if (coupon.Status != "pActive") return "優惠券目前無法領取";
            var today = TaiwanTime.Today; // 觸發程序用資料庫的 GETDATE() 日期比較
            if (coupon.StartDate > today) return "優惠券尚未開放領取";
            if (coupon.EndDate.HasValue && coupon.EndDate.Value < today) return "優惠券已過期";
            if (coupon.LeftQty <= 0) return "優惠券已被領完";

            // 2️⃣ 生日券、會員等級券、遊戲獎勵券要符合資格
            var notEligible = CheckEligibility(coupon, memberId);
            if (notEligible != null) return notEligible;

            // 3️⃣ 鎖住這張券再檢查剩餘數量與領取上限，同時有人領同一張券時會依序處理
            using var tx = _db.Database.BeginTransaction();
            var leftQty = _db.MktCoupons
                .FromSqlInterpolated($"SELECT * FROM MKT_Coupon WITH (UPDLOCK, ROWLOCK) WHERE CouponId = {couponId}")
                .Select(c => (int?)c.LeftQty)
                .FirstOrDefault();
            if (leftQty == null || leftQty <= 0) return "優惠券已被領完";

            var receiveCount = _db.UserCouponWallets
                .Count(w => w.CouponId == couponId && w.UserNumberId == memberId);
            if (receiveCount >= coupon.UserLimit)
                return "已達此優惠券領取上限";

            // 4️⃣ 建立領券紀錄；剩餘數量由觸發程序扣，程式不再扣（原本兩邊都扣，領 1 張少 2）
            _db.UserCouponWallets.Add(new UserCouponWallet
            {
                CouponId = couponId,
                UserNumberId = memberId,
                ClaimedDate = DateTime.Now,
                Status = "unuse"
            });

            try
            {
                _db.SaveChanges();
            }
            catch (DbUpdateException ex) when (ex.GetBaseException().Message.StartsWith("領取失敗"))
            {
                // 觸發程序擋下時訊息是中文（例如「領取失敗：活動已過期」），直接回給會員
                return ex.GetBaseException().Message;
            }

            tx.Commit();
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
                    // 加入判斷會員是否已領取
                    IsReceived = _db.UserCouponWallets
                        .Any(w => w.CouponId == c.CouponId && w.UserNumberId == memberId)
                })
                .OrderByDescending(c => c.CreatedDate)
                .ToList();

            return coupons;
        }


    }
}
