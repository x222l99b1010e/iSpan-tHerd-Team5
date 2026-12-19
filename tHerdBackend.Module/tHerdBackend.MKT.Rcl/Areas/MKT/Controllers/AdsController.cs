using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Abstractions;
using System.Text.Json;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Infra.Models;
using tHerdBackend.MKT.Rcl.Areas.MKT.Utils;
using tHerdBackend.MKT.Rcl.Areas.MKT.ViewModels;

namespace tHerdBackend.MKT.Rcl.Areas.MKT.Controllers
{
    [Area("MKT")]
    [AutoValidateAntiforgeryToken] // POST 都要驗防偽 token（開發規範 3.1）
    [Route("MKT/[controller]/[action]")]
    public class AdsController : Controller
    {
        private readonly tHerdDBContext _context;
        private readonly ISysAssetFileRepository _fileRepo;
        private readonly ICurrentUser _me;
        private readonly ILogger<AdsController> _logger;

        private static readonly string[] AdTypes = { "Carousel", "Popup", "Marquee" };

        public AdsController(tHerdDBContext context, ISysAssetFileRepository fileRepo, ICurrentUser me, ILogger<AdsController> logger)
        {
            _context = context;
            _fileRepo = fileRepo;
            _me = me;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Index() => View();

        // ✅ 圖片上傳（上傳至雲端）
        [HttpPost]
        public async Task<IActionResult> UploadToCloud(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return Json(new { success = false, message = "請選擇圖片" });

            try
            {
                var dto = new AssetFileUploadDto
                {
                    ModuleId = "MKT",
                    ProgId = "Ad",
                    Meta = new List<AssetFileDetailsDto>
                    {
                        new AssetFileDetailsDto
                        {
                            File = file,
                            IsActive = true,
                            AltText = Path.GetFileNameWithoutExtension(file.FileName),
                            Caption = "廣告圖片"
                        }
                    }
                };

                var result = await _fileRepo.AddFilesAsync(dto);
                var json = JsonSerializer.Serialize(result);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                bool isSuccess = root.TryGetProperty("success", out var successProp) && successProp.GetBoolean();
                if (!isSuccess)
                {
                    var msg = root.TryGetProperty("message", out var msgProp)
                        ? msgProp.GetString()
                        : "上傳失敗";
                    return Json(new { success = false, message = msg });
                }

                if (!root.TryGetProperty("data", out var dataProp) || dataProp.ValueKind != JsonValueKind.Array)
                    return Json(new { success = false, message = "上傳失敗：未取得檔案資料" });

                var first = dataProp.EnumerateArray().FirstOrDefault();
                var fileId = first.TryGetProperty("FileId", out var fid) ? fid.GetInt32() : 0;
                var fileUrl = first.TryGetProperty("FileUrl", out var furl) ? furl.GetString() : "";

                return Json(new { success = true, message = "圖片上傳成功", fileId, fileUrl });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Upload ad image failed");
                return Json(new { success = false, message = "上傳失敗，請稍後再試" });
            }
        }

        // ✅ 新增廣告畫面
        [HttpGet]
        public IActionResult Create() =>
            PartialView("~/Areas/MKT/Views/Partial/_CreateAdModal.cshtml");

        // ✅ 新增廣告（POST）
        [HttpPost]
        public async Task<IActionResult> Create(MktAd model)
        {
            if (!ModelState.IsValid)
                return Json(new { success = false, message = "資料驗證失敗" });

            if (model.StartDate == default)
                return Json(new { success = false, message = "開始日期不得為空" });

            if (model.EndDate == default)
                model.EndDate = null;

            if (!IsSafeLink(model.ButtonLink))
                return Json(new { success = false, message = LinkRuleMessage });

            if (!AdTypes.Contains(model.AdType))
                return Json(new { success = false, message = "廣告種類不正確" });

            var error = ValidateAd(model);
            if (error != null)
                return Json(new { success = false, message = error });

            // 建立者用目前登入的管理員
            model.AdId = 0;
            model.Creator = _me.UserNumberId;
            model.Reviser = null;
            model.RevisedDate = null;
            model.Status = "aActive";
            model.CreatedDate = DateTime.Now;
            model.IsActive = true;

            _context.MktAds.Add(model);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "廣告已新增" });
        }

        // ✅ FullCalendar 點擊編輯：支援 /MKT/Ads/Edit/1004
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id)
        {
            var ad = await _context.MktAds
                .Include(a => a.Img)
                .FirstOrDefaultAsync(a => a.AdId == id);

            if (ad == null)
                return NotFound();

            // ✅ 防呆：確保 Img 不為 null
            ad.Img ??= new SysAssetFile();

            return PartialView("~/Areas/MKT/Views/Partial/_EditAdModal.cshtml", ad);
        }

        // ✅ 編輯廣告（POST）
        [HttpPost]
        public async Task<IActionResult> Edit(MktAd model)
        {
            var ad = await _context.MktAds.FirstOrDefaultAsync(a => a.AdId == model.AdId);
            if (ad == null)
                return Json(new { success = false, message = "找不到廣告" });

            if (model.StartDate == default)
                return Json(new { success = false, message = "開始日期不得為空" });

            if (!IsSafeLink(model.ButtonLink))
                return Json(new { success = false, message = LinkRuleMessage });

            if (model.EndDate == default)
                model.EndDate = null;
            var error = ValidateAd(model);
            if (error != null)
                return Json(new { success = false, message = error });

            ad.Title = model.Title;
            ad.Content = model.Content;
            ad.ButtonText = model.ButtonText;
            ad.ButtonLink = model.ButtonLink;
            ad.StartDate = model.StartDate;
            ad.EndDate = model.EndDate == default ? null : model.EndDate;
            ad.IsActive = model.IsActive;
            // 前台要啟用且上架才顯示，開關打開時兩個一起設
            if (model.IsActive) ad.Status = "aActive";
            ad.Reviser = _me.UserNumberId;
            ad.RevisedDate = DateTime.Now;

            // ✅ 僅當新圖片存在時才更新 ImgId
            if (model.ImgId.HasValue && model.ImgId > 0)
                ad.ImgId = model.ImgId;

            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "更新成功" });
        }

        // ✅ 取得單一廣告（JSON 給動態用）
        [HttpGet]
        public async Task<IActionResult> GetAdById(int id)
        {
            var ad = await _context.MktAds
                .Include(a => a.Img)
                .FirstOrDefaultAsync(a => a.AdId == id);

            if (ad == null)
                return Json(new { success = false, message = "找不到該廣告" });

            return Json(new
            {
                success = true,
                data = new
                {
                    ad.AdId,
                    ad.Title,
                    ad.Content,
                    ad.AdType,
                    ad.ButtonText,
                    ad.ButtonLink,
                    ad.StartDate,
                    ad.EndDate,
                    ad.ImgId,
                    ImgUrl = ad.Img?.FileUrl ?? ""
                }
            });
        }

        // ✅ 廣告清單（DataTables 伺服器分頁）。要啟用且上架前台才會顯示，清單分類用同一套條件
        [HttpGet]
        public async Task<IActionResult> GetList([FromQuery] MktListRequest request)
        {
            var query = _context.MktAds.AsNoTracking();
            var keyword = request.CleanKeyword();
            if (keyword != null)
            {
                query = query.Where(a => a.Title.Contains(keyword) || a.Content.Contains(keyword));
            }

            return Json(await query
                .Select(a => new AdRow
                {
                    Id = a.AdId,
                    Name = a.Title,
                    Enabled = a.IsActive && a.Status == "aActive",
                    StartDate = a.StartDate,
                    EndDate = a.EndDate,
                    Type = a.AdType,
                    ImageUrl = a.Img != null ? a.Img.FileUrl : null,
                    Link = a.ButtonLink
                })
                .ToMktListAsync(request, (rows, sort, asc) => sort == "type" ? rows.OrderByDirection(r => r.Type, asc) : null));
        }

        // ✅ FullCalendar 事件資料
        [HttpGet]
        public async Task<IActionResult> GetEvents(string? start, string? end)
        {
            // 只撈日曆畫面範圍內的廣告
            var (from, to) = CalendarRange.Parse(start, end);
            var ads = await _context.MktAds
                .AsNoTracking()
                .Where(a => a.IsActive && a.Status == "aActive"
                            && a.StartDate < to && (a.EndDate == null || a.EndDate >= from))
                .Select(a => new
                {
                    id = a.AdId,
                    title = a.Title,
                    start = a.StartDate.ToString("yyyy-MM-dd"),
                    end = a.EndDate.HasValue
                        ? a.EndDate.Value.AddDays(1).ToString("yyyy-MM-dd")
                        : a.StartDate.AddDays(1).ToString("yyyy-MM-dd"),
                    backgroundColor = a.AdType == "Popup" ? "#f57c00"
                        : a.AdType == "Marquee" ? "#43a047"
                        : "#6941c6",
                    borderColor = "#ffffff",
                    textColor = "#ffffff"
                })
                .ToListAsync();

            return Json(ads);
        }

        // ✅ 真實刪除（硬刪除）
        [HttpPost]
        [Route("/MKT/Ads/Delete/{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var ad = await _context.MktAds.FirstOrDefaultAsync(a => a.AdId == id);
                if (ad == null)
                    return Json(new { success = false, message = "找不到該廣告" });

                // 有曝光紀錄或版位設定的廣告不能刪（外鍵），改成停用保留紀錄
                var inUse = await _context.MktAdLogs.AnyAsync(l => l.AdId == id)
                    || await _context.MktAdPlacementMaps.AnyAsync(m => m.AdId == id);
                if (inUse)
                {
                    ad.IsActive = false;
                    ad.Reviser = _me.UserNumberId;
                    ad.RevisedDate = DateTime.Now;
                    await _context.SaveChangesAsync();
                    return Json(new { success = true, message = "這則廣告已有曝光紀錄或版位設定，已改為停用" });
                }

                _context.MktAds.Remove(ad);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "廣告已永久刪除" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Delete ad failed. AdId={AdId}", id);
                return Json(new { success = false, message = "刪除失敗，請稍後再試" });
            }
        }

        // 新增、修改廣告共用的欄位檢查；通過回 null
        private static string? ValidateAd(MktAd m)
        {
            m.Title = m.Title?.Trim();
            if (string.IsNullOrEmpty(m.Title)) return "廣告標題不可以為空";
            if (m.EndDate.HasValue && m.EndDate.Value < m.StartDate) return "結束日期不可早於開始日期";
            return null;
        }

        private const string LinkRuleMessage = "按鈕連結只能填站內路徑（/ 開頭）、# 或 http(s):// 網址";

        // 廣告按鈕連結白名單：前台用 window.location.href 開啟，javascript: 這類連結會在前台執行
        private static bool IsSafeLink(string? link)
        {
            if (string.IsNullOrWhiteSpace(link)) return true;
            link = link.Trim();
            if (link == "#") return true;
            if (link.StartsWith("/")) return !link.StartsWith("//") && !link.StartsWith("/\\");
            return Uri.TryCreate(link, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }
    }
}
