using System.Globalization;
using tHerdBackend.Infra.Models;
using tHerdBackend.MKT.Rcl.Areas.MKT.Utils;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Abstractions;

namespace tHerdBackend.MKT.Rcl.Areas.MKT.Controllers
{
    [Area("MKT")]
    [AutoValidateAntiforgeryToken] // POST 都要驗防偽 token（開發規範 3.1）
    public class CouponsController : Controller
    {
        private readonly tHerdDBContext _context;
        private readonly ICurrentUser _me;
        private readonly ILogger<CouponsController> _logger;

        public CouponsController(tHerdDBContext context, ICurrentUser me, ILogger<CouponsController> logger)
        {
            _context = context;
            _me = me;
            _logger = logger;
        }

        // 頁面 Index
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            // 例外交給全站錯誤頁處理，不把例外內容顯示在畫面上
            var campaigns = await _context.MktCampaigns
                .AsNoTracking()
                .ToListAsync();

            ViewBag.Campaigns = campaigns;
            return View();
        }

        // 取得日曆事件
        [HttpGet]
        public async Task<IActionResult> GetEvents(string? start, string? end)
        {
			var tz = TimeZoneInfo.FindSystemTimeZoneById("Taipei Standard Time");
			// 只撈日曆畫面範圍內的優惠券
			var (from, to) = CalendarRange.Parse(start, end);
			var coupons = await _context.MktCoupons
                .AsNoTracking()
                .Where(c => c.StartDate < to && (c.EndDate == null || c.EndDate >= from))
                .Select(c => new { c.CouponId, c.CouponName, c.StartDate, c.EndDate, c.IsActive })
                .ToListAsync();

            var events = coupons.Select(c => new
            {
                id = c.CouponId,
                title = c.CouponName,
				//start = c.StartDate,
				//end = c.EndDate,
				start = new DateTimeOffset(c.StartDate, tz.GetUtcOffset(c.StartDate)),
				end = c.EndDate.HasValue ? new DateTimeOffset(c.EndDate.Value, tz.GetUtcOffset(c.EndDate.Value)) : (DateTimeOffset?)null,
				color = c.IsActive ? ColorHelper.ColorFor(c.CouponId) : "#9e9e9e"
            });

            return Json(events);
        }

        // 清單每頁筆數只接受這幾個值
        private static readonly int[] PageSizes = { 10, 25, 50, 100 };

        // 優惠券清單（DataTables 伺服器分頁）。
        // 分類看實際能不能使用：停用 > 已結束 > 尚未開始 > 進行中，每張券只會落在一類
        [HttpGet]
        public async Task<IActionResult> GetList(int draw, int start, int length, string? tab, string? keyword, string? sort, string? dir)
        {
            var now = DateTime.Now;
            var query = _context.MktCoupons.AsNoTracking();

            keyword = keyword?.Trim();
            if (!string.IsNullOrEmpty(keyword))
            {
                if (keyword.Length > 50) keyword = keyword[..50];
                query = query.Where(c => c.CouponName.Contains(keyword)
                    || c.CouponCode.Contains(keyword)
                    || c.Campaign.CampaignName.Contains(keyword));
            }

            // 各分類筆數一次查完（沒有任何資料時查不到群組，全部當 0）
            var sum = await query
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    All = g.Count(),
                    Disabled = g.Count(c => !c.IsActive),
                    Ended = g.Count(c => c.IsActive && c.EndDate < now),
                    Upcoming = g.Count(c => c.IsActive && (c.EndDate == null || c.EndDate >= now) && c.StartDate > now)
                })
                .FirstOrDefaultAsync();
            var all = sum?.All ?? 0;
            var disabled = sum?.Disabled ?? 0;
            var ended = sum?.Ended ?? 0;
            var upcoming = sum?.Upcoming ?? 0;
            var active = all - disabled - ended - upcoming;

            int total;
            switch (tab)
            {
                case "all":
                    total = all;
                    break;
                case "disabled":
                    total = disabled;
                    query = query.Where(c => !c.IsActive);
                    break;
                case "ended":
                    total = ended;
                    query = query.Where(c => c.IsActive && c.EndDate < now);
                    break;
                case "upcoming":
                    total = upcoming;
                    query = query.Where(c => c.IsActive && (c.EndDate == null || c.EndDate >= now) && c.StartDate > now);
                    break;
                default:
                    total = active;
                    query = query.Where(c => c.IsActive && c.StartDate <= now && (c.EndDate == null || c.EndDate >= now));
                    break;
            }

            var asc = dir == "asc";
            var ordered = sort switch
            {
                "name" => asc ? query.OrderBy(c => c.CouponName) : query.OrderByDescending(c => c.CouponName),
                "left" => asc ? query.OrderBy(c => c.LeftQty) : query.OrderByDescending(c => c.LeftQty),
                _ => asc ? query.OrderBy(c => c.StartDate) : query.OrderByDescending(c => c.StartDate)
            };

            var rows = await ordered
                .ThenByDescending(c => c.CouponId) // 同值時順序固定，換頁不會重複或漏掉
                .Skip(Math.Max(start, 0))
                .Take(PageSizes.Contains(length) ? length : PageSizes[0])
                .Select(c => new
                {
                    c.CouponId,
                    c.CouponName,
                    c.CouponCode,
                    c.Campaign.CampaignName,
                    c.DiscountAmount,
                    c.DiscountPercent,
                    c.StartDate,
                    c.EndDate,
                    c.LeftQty,
                    c.TotQty,
                    c.IsActive
                })
                .ToListAsync();

            static string Format(DateTime value) => value.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
            var data = rows.Select(c => new
            {
                id = c.CouponId,
                name = c.CouponName,
                code = c.CouponCode,
                campaign = c.CampaignName,
                amount = c.DiscountAmount,
                percent = c.DiscountPercent,
                start = Format(c.StartDate),
                end = c.EndDate.HasValue ? Format(c.EndDate.Value) : null,
                endBeforeStart = c.EndDate < c.StartDate,
                left = c.LeftQty,
                total = c.TotQty,
                state = !c.IsActive ? "disabled" : c.EndDate < now ? "ended" : c.StartDate > now ? "upcoming" : "active"
            });

            return Json(new
            {
                draw,
                recordsTotal = total,
                recordsFiltered = total,
                data,
                counts = new { active, upcoming, ended, disabled, all }
            });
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
            if (model == null || !ModelState.IsValid)
                return Json(new { success = false, message = "資料驗證失敗" });

            var error = ValidateRule(model);
            if (error != null)
                return Json(new { success = false, message = error });

            // 建立者用目前登入的管理員，不採用請求的值
            model.RuleId = 0;
            model.Creator = _me.UserNumberId;
            model.CreatedDate = DateTime.Now;

            try
            {
                _context.MktCouponRules.Add(model);
                _context.SaveChanges();
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Create coupon rule failed");
                return Json(new { success = false, message = "新增規則失敗，請稍後再試" });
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
            if (model == null || !ModelState.IsValid)
                return Json(new { success = false, message = "資料驗證失敗" });

            var rule = _context.MktCouponRules.Find(model.RuleId);
            if (rule == null)
                return Json(new { success = false, message = "找不到規則" });

            var error = ValidateRule(model);
            if (error != null)
                return Json(new { success = false, message = error });

            // 只改編輯畫面上的欄位；建立者、建立時間維持原值
            rule.CouponType = model.CouponType;
            rule.DefaultCondition = model.DefaultCondition;
            rule.Description = model.Description;
            rule.IsActive = model.IsActive;

            _context.SaveChanges();

            return Json(new { success = true });
        }

        // 規則欄位檢查：類型必填；使用門檻是結帳時的滿額金額，要是 0 以上的數字
        private static string? ValidateRule(MktCouponRule m)
        {
            m.CouponType = m.CouponType?.Trim();
            m.DefaultCondition = m.DefaultCondition?.Trim();
            m.Description = m.Description?.Trim();
            if (string.IsNullOrEmpty(m.CouponType)) return "優惠券類型必填";
            if (string.IsNullOrEmpty(m.DefaultCondition)) return "使用門檻必填";
            if (!decimal.TryParse(m.DefaultCondition, out var amount) || amount < 0)
                return "使用門檻請填 0 以上的金額（例如 500）";
            return null;
        }

        // 新增、修改優惠券共用的欄位檢查；通過回 null
        private string? ValidateCoupon(MktCoupon m)
        {
            m.CouponName = m.CouponName?.Trim();
            m.CouponCode = m.CouponCode?.Trim();
            if (string.IsNullOrEmpty(m.CouponName)) return "優惠券名稱 不可以為空";
            if (string.IsNullOrEmpty(m.CouponCode)) return "優惠券代碼 不可以為空";
            if (m.StartDate == default) return "請填寫優惠券開始日期";
            if (m.TotQty < 1) return "總數量至少要 1 張";
            if (m.UserLimit < 1) return "每人限領至少要 1 張";
            if (m.ValidHours < 1) return "有效時數至少要 1 小時";

            var hasAmount = m.DiscountAmount is not null and not 0;
            var hasPercent = m.DiscountPercent is not null and not 0;
            if (hasAmount && hasPercent) return "折扣金額與折扣百分比只能填一個";
            if (!hasAmount && !hasPercent) return "請填寫折扣金額或折扣百分比";
            if (hasAmount && m.DiscountAmount < 0) return "折扣金額不可以是負數";
            if (hasPercent && (m.DiscountPercent < 0 || m.DiscountPercent > 100)) return "折扣百分比要在 0～100 之間";

            if (!_context.MktCouponRules.Any(r => r.RuleId == m.RuleId)) return "找不到對應的優惠規則";
            if (_context.MktCoupons.Any(c => c.CouponId != m.CouponId && c.CouponCode == m.CouponCode))
                return "優惠券代碼已存在，請使用其他代碼";
            if (_context.MktCoupons.Any(c => c.CouponId != m.CouponId && c.CouponName == m.CouponName))
                return "優惠券名稱已存在，請使用其他名稱";
            return null;
        }

        [HttpPost]
        public IActionResult CreateCoupon([FromBody] MktCoupon model)
        {
            if (model == null || !ModelState.IsValid)
                return Json(new { success = false, message = "資料驗證失敗" });

            model.CouponId = 0;
            var error = ValidateCoupon(model);
            if (error != null)
                return Json(new { success = false, message = error });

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

            // 建立者用目前登入的管理員；剩餘數量等於總數量
            model.Creator = _me.UserNumberId;
            model.CreatedDate = DateTime.Now;
            model.LeftQty = model.TotQty;

            try
            {
                _context.MktCoupons.Add(model);
                _context.SaveChanges();
                return Json(new { success = true });
            }
            catch (DbUpdateException ex)
            {
                // 同時有人新增相同代碼、名稱時，唯一索引會擋下
                var msg = ex.GetBaseException().Message;
                if (msg.Contains("UQ_MKT_Coupon_CouponName"))
                    return Json(new { success = false, message = "優惠券名稱已存在，請使用其他名稱" });
                if (msg.Contains("UQ_MKT_Coupon_CouponCode"))
                    return Json(new { success = false, message = "優惠券代碼已存在，請使用其他代碼" });

                _logger.LogError(ex, "Create coupon failed");
                return Json(new { success = false, message = "新增失敗，請稍後再試" });
            }
        }

        [HttpPost]
        public IActionResult UpdateCoupon([FromBody] MktCoupon model)
        {
            if (model == null || !ModelState.IsValid)
                return Json(new { success = false, message = "資料驗證失敗" });

            var error = ValidateCoupon(model);
            if (error != null)
                return Json(new { success = false, message = error });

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

            try
            {
                _context.SaveChanges();
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Update coupon failed. CouponId={CouponId}", model.CouponId);
                return Json(new { success = false, message = "更新失敗，請稍後再試" });
            }

            return Json(new { success = true });
        }

        // POST: 刪除優惠券
        [HttpPost]
        public IActionResult DeleteCoupon(int id)
        {
            var coupon = _context.MktCoupons.Find(id);
            if (coupon == null)
                return Json(new { success = false, message = "找不到優惠券" });

            // 已經有會員領取或訂單用過的券不能刪（外鍵），改成停用保留紀錄
            var inUse = _context.UserCouponWallets.Any(w => w.CouponId == id)
                || _context.OrdOrders.Any(o => o.CouponId == id)
                || _context.OrdOrderAdjustments.Any(a => a.CouponId == id);
            if (inUse)
            {
                coupon.IsActive = false;
                _context.SaveChanges();
                return Json(new { success = true, message = "這張優惠券已有會員領取或訂單使用，已改為停用" });
            }

            _context.MktCoupons.Remove(coupon);
            _context.SaveChanges();

            return Json(new { success = true, message = "優惠券已刪除" });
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
