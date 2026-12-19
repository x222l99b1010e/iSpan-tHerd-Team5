using tHerdBackend.Core.Abstractions;
using tHerdBackend.Infra.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.MKT.Rcl.Areas.MKT.Utils;
using tHerdBackend.MKT.Rcl.Areas.MKT.ViewModels;

namespace tHerdBackend.MKT.Rcl.Areas.MKT.Controllers
{
    [Area("MKT")]
    [AutoValidateAntiforgeryToken] // POST 都要驗防偽 token（開發規範 3.1）
    public class CampaignsController : Controller
    {
        private readonly tHerdDBContext _context;
        private readonly ICurrentUser _me;
        private readonly ILogger<CampaignsController> _logger;

        public CampaignsController(tHerdDBContext context, ICurrentUser me, ILogger<CampaignsController> logger)
        {
            _context = context;
            _me = me;
            _logger = logger;
        }

        // GET: MKT/Campaigns/Index
        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        // GET: MKT/Campaigns/CreateCampaign
        [HttpGet]
        public IActionResult CreateCampaign()
        {
            return View();
        }

        [HttpPost]
        public IActionResult CreateCampaign([FromBody]MktCampaign model)
        {
            if (model == null || !ModelState.IsValid)
                return Json(new { success = false, message = "資料驗證失敗" });

            var error = ValidateCampaign(model);
            if (error != null)
                return Json(new { success = false, message = error });

            // 檢查開始與結束時間
            if (model.EndDate.HasValue && model.StartDate > model.EndDate.Value)
            {
                return Json(new { success = false, message = "開始時間不可晚於結束時間" });
            }
            if (string.IsNullOrWhiteSpace(model.CampaignType))
            {
                model.CampaignType = "cmd"; // 預設值
            }
            // 建立者用目前登入的管理員，不採用請求的值
            model.CampaignId = 0;
            model.Creator = _me.UserNumberId;
            model.CreatedDate = DateTime.Now;
            model.Reviser = null;
            model.RevisedDate = null;
            _context.MktCampaigns.Add(model);
            

            try
            {
                _context.SaveChanges();
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                // 例外內容只寫 log，不回給畫面
                _logger.LogError(ex, "Create campaign failed");
                return Json(new { success = false, message = "新增失敗，請稍後再試" });
            }

        }


        // GET: 取得活動事件
        [HttpGet]
        public async Task<IActionResult> GetEvents(string? start, string? end)
        {
            // 只撈日曆畫面範圍內的活動
            var (from, to) = CalendarRange.Parse(start, end);
            var campaigns = await _context.MktCampaigns
                .AsNoTracking()
                .Where(c => c.StartDate < to && (c.EndDate == null || c.EndDate >= from))
                .Select(c => new { c.CampaignId, c.CampaignName, c.StartDate, c.EndDate, c.IsActive })
                .ToListAsync();

            var events = campaigns.Select(c => new
            {
                id = c.CampaignId,
                title = c.CampaignName,
                // 只填日期，用整天事件；月曆的結束日不含當天，所以加一天
                start = c.StartDate.ToString("yyyy-MM-dd"),
                end = c.EndDate?.AddDays(1).ToString("yyyy-MM-dd"),
                color = c.IsActive ? ColorHelper.ColorFor(c.CampaignId) : "#9e9e9e"
            }).ToList();

            return Ok(events);
        }

        // GET: 活動清單（DataTables 伺服器分頁）。前台只看啟用與期間，清單分類用同一套條件
        [HttpGet]
        public async Task<IActionResult> GetList([FromQuery] MktListRequest request)
        {
            var query = _context.MktCampaigns.AsNoTracking();
            var keyword = request.CleanKeyword();
            if (keyword != null)
            {
                query = query.Where(c => c.CampaignName.Contains(keyword) || c.CampaignDescription.Contains(keyword));
            }

            return Json(await query
                .Select(c => new CampaignRow
                {
                    Id = c.CampaignId,
                    Name = c.CampaignName,
                    Enabled = c.IsActive,
                    StartDate = c.StartDate,
                    EndDate = c.EndDate,
                    Description = c.CampaignDescription,
                    CouponCount = c.MktCoupons.Count()
                })
                .ToMktListAsync(request, (rows, sort, asc) => sort == "coupons" ? rows.OrderByDirection(r => r.CouponCount, asc) : null));
        }

        // GET: 取得單筆活動
        [HttpGet]
        public async Task<IActionResult> GetEventById(int id)
        {
            var campaign = await _context.MktCampaigns
                .AsNoTracking()
                .Where(c => c.CampaignId == id)
                .Select(c => new
                {
                    id = c.CampaignId,
                    title = c.CampaignName,
                    type = c.CampaignType,
                    description = c.CampaignDescription,
                    productType = c.ProductType,
                    status = c.Status,
                    startDate = c.StartDate,
                    endDate = c.EndDate,
                    imgId = c.ImgId,
                    isActive = c.IsActive,
                    creator = c.Creator,
                    createDate = c.CreatedDate,
                    reviser = c.Reviser,
                    revisedDate = c.RevisedDate
                })
                .FirstOrDefaultAsync();

            if (campaign == null)
                return NotFound();

            return Ok(campaign);
        }

        // POST: 刪除活動
        [HttpPost]
        public IActionResult DeleteCampaign(int id)
        {
            var campaign = _context.MktCampaigns.Find(id);
            if (campaign == null)
                return Json(new { success = false, message = "找不到活動" });

            // 底下還有優惠券的活動不能刪（外鍵），改成停用保留紀錄
            if (_context.MktCoupons.Any(c => c.CampaignId == id))
            {
                campaign.IsActive = false;
                campaign.Reviser = _me.UserNumberId;
                campaign.RevisedDate = DateTime.Now;
                _context.SaveChanges();
                return Json(new { success = true, message = "這個活動底下還有優惠券，已改為停用" });
            }

            _context.MktCampaigns.Remove(campaign);
            _context.SaveChanges();
            return Json(new { success = true, message = "活動已刪除" });
        }

        [HttpPost]
        public IActionResult UpdateCampaign([FromBody] MktCampaign model)
        {
            if (model == null || !ModelState.IsValid)
                return Json(new { success = false, message = "資料驗證失敗" });

            var error = ValidateCampaign(model);
            if (error != null)
                return Json(new { success = false, message = error });

            // 檢查開始與結束時間
            if (model.EndDate.HasValue && model.StartDate > model.EndDate.Value)
            {
                return Json(new { success = false, message = "開始時間不可晚於結束時間" });
            }

            // 讀出原資料，只改編輯畫面上的欄位；建立者、建立時間不採用請求的值
            var campaign = _context.MktCampaigns.Find(model.CampaignId);
            if (campaign == null)
                return Json(new { success = false, message = "找不到活動" });

            campaign.CampaignName = model.CampaignName;
            campaign.CampaignDescription = model.CampaignDescription;
            campaign.ProductType = model.ProductType;
            campaign.Status = model.Status;
            campaign.StartDate = model.StartDate;
            campaign.EndDate = model.EndDate;
            campaign.ImgId = model.ImgId;
            campaign.IsActive = model.IsActive;

            // 強制固定活動類型
            campaign.CampaignType = "cmd";

            // 修改人與修改時間
            campaign.Reviser = _me.UserNumberId;
            campaign.RevisedDate = DateTime.Now;

            try
            {
                _context.SaveChanges();
                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Update campaign failed. CampaignId={CampaignId}", model.CampaignId);
                return Json(new { success = false, message = "更新失敗，請稍後再試" });
            }
        }

        // 新增、修改活動共用的欄位檢查；通過回 null
        private static string? ValidateCampaign(MktCampaign m)
        {
            m.CampaignName = m.CampaignName?.Trim();
            if (string.IsNullOrEmpty(m.CampaignName)) return "活動名稱不可以為空";
            if (m.StartDate == default) return "請填寫活動開始日期";
            return null;
        }
    }
}