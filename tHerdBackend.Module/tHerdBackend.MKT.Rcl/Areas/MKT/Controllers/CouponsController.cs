using tHerdBackend.Infra.Models;
using tHerdBackend.MKT.Rcl.Areas.MKT.Utils;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace tHerdBackend.MKT.Rcl.Areas.MKT.Controllers
{
    [Area("MKT")]
    public class CouponsController : Controller
    {
        private readonly tHerdDBContext _context;
        public CouponsController(tHerdDBContext context)
        {
            _context = context;
        }

        // 頁面 Index
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            try
            {
                var campaigns = await _context.MktCampaigns
                    .AsNoTracking()
                    .ToListAsync();

                ViewBag.Campaigns = campaigns;
                return View();
            }
            catch (Exception ex)
            {
                // 除錯時先這樣寫，正式環境請用 Log
                return Content("載入 Coupons 頁面時發生錯誤：" + ex.Message);
            }
        }

        // 取得日曆事件
        [HttpGet]
        public async Task<IActionResult> GetEvents()
        {
			var tz = TimeZoneInfo.FindSystemTimeZoneById("Taipei Standard Time");
			var coupons = await _context.MktCoupons
                .AsNoTracking()
                .Include(c => c.Campaign)
                .ToListAsync();

            var events = coupons.Select(c => new
            {
                id = c.CouponId,
                title = c.CouponName,
				//start = c.StartDate,
				//end = c.EndDate,
				start = new DateTimeOffset(c.StartDate, tz.GetUtcOffset(c.StartDate)),
				end = c.EndDate.HasValue ? new DateTimeOffset(c.EndDate.Value, tz.GetUtcOffset(c.EndDate.Value)) : (DateTimeOffset?)null,
				color = c.IsActive ? ColorHelper.RandomColor() : "#9e9e9e"
            });

            return Json(events);
        }

        // 取得優惠券總數
        [HttpGet]
        public async Task<IActionResult> GetTotalCount()
        {
            var count = await _context.MktCoupons.CountAsync();
            return Json(new { count });
        }

        // 依 ID 取得優惠券
        [HttpGet]
        public async Task<IActionResult> GetCouponById(int id)
        {
            var coupon = await _context.MktCoupons
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.CouponId == id);

            if (coupon == null)
                return Json(null);

            return Json(coupon);
        }

        // 取得有效規則
        [HttpGet]
        public IActionResult GetActiveRules()
        {
            var rules = _context.MktCouponRules
                .Where(r => r.IsActive)
                .Select(r => new {
                    r.RuleId,
                    r.DefaultCondition,
                    r.CouponType
                })
                .ToList();

            return Json(rules);
        }


        // GET: 新增規則 Partial
        [HttpGet]
        public IActionResult CreateRule()
        {
            return PartialView("~/Areas/MKT/Views/Partial/_CouponRule.cshtml");
        }

        [HttpPost]
        public IActionResult CreateRule([FromBody] MktCouponRule model)
        {
            try
            {
                Console.WriteLine($"[DEBUG] 接收到的 model: {System.Text.Json.JsonSerializer.Serialize(model)}");

                if (!ModelState.IsValid)
                    return Json(new { success = false, message = "資料驗證失敗" });

                model.CreatedDate = DateTime.Now;

                _context.MktCouponRules.Add(model);
                _context.SaveChanges();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ERROR] " + ex.ToString());
                return Json(new { success = false, message = ex.InnerException?.Message ?? ex.Message });
            }
        }




        // GET: 修改規則 Partial
        [HttpGet]
        public IActionResult EditRule()
        {
            return PartialView("~/Areas/MKT/Views/Partial/_EditCouponRule.cshtml");
        }

        [HttpPost]
        public IActionResult EditRule([FromBody] MktCouponRule model)
        {
            if (!ModelState.IsValid)
                return Json(new { success = false, message = "資料驗證失敗" });

            var rule = _context.MktCouponRules.Find(model.RuleId);
            if (rule == null)
                return Json(new { success = false, message = "找不到規則" });

            // 更新欄位
            rule.CouponType = model.CouponType ?? rule.CouponType;  // ⚠️ 不能為 null
            rule.DefaultCondition = model.DefaultCondition;
            rule.Description = model.Description;
            rule.IsActive = model.IsActive;
            rule.Creator = model.Creator;
            rule.CreatedDate = DateTime.Now;

            _context.MktCouponRules.Update(rule);
            _context.SaveChanges();

            return Json(new { success = true });
        }




        [HttpPost]
        public IActionResult CreateCoupon([FromBody] MktCoupon model)
        {
            try
            {
                Console.WriteLine($"[DEBUG] CouponCode={model.CouponCode}, Raw Request={HttpContext.Request.Body}");
                if (!ModelState.IsValid)
                    return Json(new { success = false, message = "資料驗證失敗" });

                // 強制 Trim
                model.CouponCode = model.CouponCode?.Trim();

                if (string.IsNullOrWhiteSpace(model.CouponCode))
                    return Json(new { success = false, message = "優惠券代碼 不可以為空" });

                var campaign = _context.MktCampaigns.Find(model.CampaignId);
                if (campaign == null)
                    return Json(new { success = false, message = "找不到對應的活動" });

                // ===== 時間驗證 =====
                if (model.StartDate < campaign.StartDate)
                    return Json(new { success = false, message = "優惠券開始日期 不可以早於 活動開始日期" });

                if (campaign.EndDate.HasValue && model.StartDate > campaign.EndDate.Value)
                    return Json(new { success = false, message = "優惠券開始日期 不可以晚於 活動結束日期" });

                if (model.EndDate.HasValue && campaign.EndDate.HasValue && model.EndDate > campaign.EndDate.Value)
                    return Json(new { success = false, message = "優惠券結束日期 不可以晚於 活動結束日期" });

                if (model.EndDate.HasValue && model.StartDate > model.EndDate.Value)
                    return Json(new { success = false, message = "優惠券開始日期 不可以晚於 優惠券結束日期" });

                model.CreatedDate = DateTime.Now;
                model.LeftQty = model.TotQty;

                _context.MktCoupons.Add(model);
                _context.SaveChanges();

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ERROR] " + ex);

                string errorMsg = ex.InnerException?.Message ?? ex.Message;

                // SQL 唯一鍵錯誤
                if (errorMsg.Contains("UQ_MKT_Coupon_CouponName"))
                {
                    return Json(new { success = false, message = "優惠券名稱已存在，請使用其他名稱" });
                }
                if (errorMsg.Contains("UQ_MKT_Coupon_CouponCode"))
                {
                    return Json(new { success = false, message = "優惠券代碼已存在，請使用其他代碼" });
                }

                // 其他錯誤一律回傳中文
                return Json(new { success = false, message = "發生錯誤：" + errorMsg });
            }


        }

        // POST: 修改優惠券
        [HttpPost]
        public IActionResult UpdateCoupon([FromBody] MktCoupon model)
        {
            if (!ModelState.IsValid)
                return Json(new { success = false, message = "資料驗證失敗" });

            var campaign = _context.MktCampaigns.Find(model.CampaignId);
            if (campaign == null)
                return Json(new { success = false, message = "找不到對應的活動" });

            // ===== 時間驗證 =====
            if (model.StartDate < campaign.StartDate)
                return Json(new { success = false, message = "優惠券開始日期 不可以早於 活動開始日期" });

            if (campaign.EndDate.HasValue && model.StartDate > campaign.EndDate.Value)
                return Json(new { success = false, message = "優惠券開始日期 不可以晚於 活動結束日期" });

            if (model.EndDate.HasValue && model.EndDate.Value < campaign.StartDate)
                return Json(new { success = false, message = "優惠券結束日期 不可以早於 活動開始日期" });

            if (model.EndDate.HasValue && campaign.EndDate.HasValue && model.EndDate > campaign.EndDate.Value)
                return Json(new { success = false, message = "優惠券結束日期 不可以晚於 活動結束日期" });

            if (model.EndDate.HasValue && model.StartDate > model.EndDate.Value)
                return Json(new { success = false, message = "優惠券開始日期 不可以晚於 優惠券結束日期" });

            // ===== 必填檢查 =====
            if (string.IsNullOrWhiteSpace(model.CouponCode))
                return Json(new { success = false, message = "優惠券代碼 不可以為空" });

            // 讀出原資料，只改編輯畫面上的欄位；剩餘數量、建立者、建立時間不採用請求的值
            var coupon = _context.MktCoupons.Find(model.CouponId);
            if (coupon == null)
                return Json(new { success = false, message = "找不到優惠券" });

            // 總數量改變時，剩餘數量跟著增減；不能少於已經被領走的張數
            if (model.TotQty != coupon.TotQty)
            {
                var claimed = _context.UserCouponWallets.Count(w => w.CouponId == coupon.CouponId);
                if (model.TotQty < claimed)
                    return Json(new { success = false, message = $"總數量不可以少於已領取的 {claimed} 張" });
                coupon.LeftQty = Math.Max(0, coupon.LeftQty + (model.TotQty - coupon.TotQty));
                coupon.TotQty = model.TotQty;
            }

            coupon.CampaignId = model.CampaignId;
            coupon.RuleId = model.RuleId;
            coupon.CouponName = model.CouponName;
            coupon.CouponCode = model.CouponCode;
            coupon.Status = model.Status;
            coupon.StartDate = model.StartDate;
            coupon.EndDate = model.EndDate;
            coupon.DiscountAmount = model.DiscountAmount;
            coupon.DiscountPercent = model.DiscountPercent;
            coupon.UserLimit = model.UserLimit;
            coupon.ValidHours = model.ValidHours;
            coupon.IsActive = model.IsActive;

            _context.SaveChanges();

            return Json(new { success = true });
        }

        // POST: 刪除優惠券
        [HttpPost]
        public IActionResult DeleteCoupon(int id)
        {
            var coupon = _context.MktCoupons.Find(id);
            if (coupon == null)
                return Json(new { success = false, message = "找不到優惠券" });

            _context.MktCoupons.Remove(coupon);
            _context.SaveChanges();

            return Json(new { success = true });
        }

        [HttpGet]
        public IActionResult GetRuleById(int id)
        {
            var rule = _context.MktCouponRules
                .Where(r => r.RuleId == id)
                .Select(r => new {
                    r.RuleId,
                    r.CouponType,
                    r.DefaultCondition,
                    r.Description,
                    r.IsActive,
                    r.Creator,
                    r.CreatedDate
                })
                .FirstOrDefault();

            if (rule == null)
                return Json(new { success = false, message = "找不到規則" });

            return Json(rule);
        }


    }
}
