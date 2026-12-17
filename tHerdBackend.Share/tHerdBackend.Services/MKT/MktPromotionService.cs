using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.MKT
{
    public class MktPromotionService : IMktPromotionService
    {
        private readonly tHerdDBContext _db;

        public MktPromotionService(tHerdDBContext db)
        {
            _db = db;
        }

        public async Task<PromotionCalculateResponseDto> CalculatePromotionAsync(PromotionCalculateRequestDto dto)
        {
            var response = new PromotionCalculateResponseDto();

            // 1️⃣ 驗證會員是否存在且啟用
            var userExists = await _db.AspNetUsers
                .AnyAsync(u => u.UserNumberId == dto.UserNumberId && u.IsActive);

            if (!userExists)
            {
                return new PromotionCalculateResponseDto
                {
                    Success = false,
                    Message = "會員不存在或未啟用，請重新登入或註冊帳號。"
                };
            }

            // 2️⃣ 若沒輸入優惠券，直接回傳 0 折扣
            if (string.IsNullOrWhiteSpace(dto.CouponId))
            {
                response.Success = true;
                response.Message = "未使用優惠券";
                response.Data = new PromotionCalculateResponseDto.PromotionData();
                return response;
            }

            if (dto.Subtotal < 0)
                return new PromotionCalculateResponseDto { Success = false, Message = "商品小計不正確" };

            // 3️⃣ 嘗試以數字或字串查優惠券
            var couponKey = dto.CouponId.Trim();
            bool isNumeric = int.TryParse(couponKey, out int parsedId);
            var couponQuery = _db.MktCoupons.AsNoTracking().AsQueryable();

            if (isNumeric)
                couponQuery = couponQuery.Where(c => c.CouponId == parsedId && c.IsActive);
            else
                couponQuery = couponQuery.Where(c => c.CouponCode == couponKey && c.IsActive);

            var coupon = await couponQuery.FirstOrDefaultAsync();

            if (coupon == null)
                return new PromotionCalculateResponseDto { Success = false, Message = "優惠券不存在或已停用" };

            if (DateTime.Now < coupon.StartDate || DateTime.Now > coupon.EndDate)
                return new PromotionCalculateResponseDto { Success = false, Message = "優惠券不在有效期限內" };

            // 會員錢包裡要有一張還沒用過的（結帳時也是這樣檢查）
            var owns = await _db.UserCouponWallets
                .AnyAsync(w => w.UserNumberId == dto.UserNumberId && w.CouponId == coupon.CouponId && w.Status == "unuse");
            if (!owns)
                return new PromotionCalculateResponseDto { Success = false, Message = "您沒有這張優惠券，或已經使用過" };

            // 4️⃣ 取得規則資料
            var rule = await _db.MktCouponRules.AsNoTracking().FirstOrDefaultAsync(r => r.RuleId == coupon.RuleId);

            // 滿額門檻：沒填當作沒有門檻；填了但不是數字或是負數，代表規則設定錯誤，不給折扣
            decimal condition = 0m;
            if (!string.IsNullOrWhiteSpace(rule?.DefaultCondition))
            {
                if (!decimal.TryParse(rule.DefaultCondition.Trim(), out condition) || condition < 0)
                    return new PromotionCalculateResponseDto { Success = false, Message = "優惠券規則設定有誤，請聯絡客服" };
            }

            if (dto.Subtotal < condition)
                return new PromotionCalculateResponseDto
                {
                    Success = false,
                    Message = $"未達滿額 {condition} 元"
                };

            // 5️⃣ 計算折扣：有折扣金額用金額；沒有就用折扣百分比（折掉小計的百分之幾），最多折到小計為止
            decimal discount;
            if (coupon.DiscountAmount is > 0)
                discount = coupon.DiscountAmount.Value;
            else if (coupon.DiscountPercent is > 0 and <= 100)
                discount = Math.Round(dto.Subtotal * coupon.DiscountPercent.Value / 100m, 0, MidpointRounding.AwayFromZero);
            else
                return new PromotionCalculateResponseDto { Success = false, Message = "優惠券折扣設定有誤，請聯絡客服" };
            discount = Math.Min(discount, dto.Subtotal);

            var detail = new PromotionCalculateResponseDto.DiscountDetail
            {
                CouponId = coupon.CouponId,
                CouponCode = coupon.CouponCode,
                CouponType = rule?.CouponType ?? "pmd",
                CouponName = coupon.CouponName,
                DiscountAmount = discount,
                DefaultCondition = condition,
                Description = !string.IsNullOrEmpty(rule?.Description)
                    ? rule.Description
                    : coupon.DiscountAmount is > 0
                        ? $"滿{condition}折{discount:F2}"
                        : $"滿{condition}折{coupon.DiscountPercent:0.##}%"
            };

            response.Success = true;
            response.Message = "折扣計算成功";
            response.Data = new PromotionCalculateResponseDto.PromotionData
            {
                Discounts = new List<PromotionCalculateResponseDto.DiscountDetail> { detail }
            };

            return response;
        }

    }

}
