using tHerdBackend.CS.Rcl.Areas.CS.Utils;
using tHerdBackend.CS.Rcl.Areas.CS.ViewModels;
using tHerdBackend.Infra.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Text.RegularExpressions;
using tHerdBackend.Services.Common;

namespace tHerdBackend.CS.Rcl.Areas.CS.Controllers
{
    /// <summary>
    /// FAQ 內容管理。新增、編輯只走 Ajax 版（CreateAjax／EditAjax），
    /// 答案 HTML 存檔前經過白名單過濾（前台用 v-html 顯示）。
    /// </summary>
    [Area("CS")]
    public class FaqsController : Controller
    {
        private const int MaxKeywords = 50;
        private const int MaxPreviewLength = 500;
        private const int MaxKeywordLength = 100;
        private static readonly Regex TagRegex = new("<[^>]*>", RegexOptions.Compiled, TimeSpan.FromSeconds(1));

        private readonly tHerdDBContext _context;
        private readonly ILogger<FaqsController> _logger;

        public FaqsController(tHerdDBContext context, ILogger<FaqsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        public IActionResult Index() => View();

        // 清單資料（DataTables 伺服器分頁）
        [HttpGet]
        public async Task<IActionResult> GetList([FromQuery] CsListRequest request)
        {
            var query = _context.CsFaqs.AsNoTracking();
            var keyword = request.CleanKeyword();
            if (keyword != null)
            {
                query = query.Where(f => f.Title.Contains(keyword)
                    || f.AnswerHtml.Contains(keyword)
                    || f.Category.CategoryName.Contains(keyword));
            }

            var total = await query.CountAsync();

            var asc = request.Ascending;
            var ordered = request.Sort switch
            {
                "title" => query.OrderByDirection(f => f.Title, asc),
                "category" => query.OrderByDirection(f => f.Category.CategoryName, asc),
                "published" => query.OrderByDirection(f => f.LastPublishedTime, asc),
                "created" => query.OrderByDirection(f => f.CreatedDate, asc),
                "revised" => query.OrderByDirection(f => f.RevisedDate, asc),
                // 預設：排序值小的在前，同值時最近發布的在前
                "order" => query.OrderByDirection(f => f.OrderSeq, asc).ThenByDescending(f => f.LastPublishedTime),
                _ => query.OrderBy(f => f.OrderSeq).ThenByDescending(f => f.LastPublishedTime)
            };

            var page = await ordered
                .ThenByDescending(f => f.FaqId)
                .Skip(request.Skip)
                .Take(request.Take)
                .Select(f => new
                {
                    f.FaqId,
                    f.Title,
                    f.AnswerHtml,
                    f.OrderSeq,
                    f.LastPublishedTime,
                    f.IsActive,
                    f.CreatedDate,
                    f.RevisedDate,
                    f.Category.CategoryName
                })
                .ToListAsync();

            return Json(request.Result(total, page.Select(f => new
            {
                id = f.FaqId,
                title = f.Title,
                answer = PlainText(f.AnswerHtml),
                category = f.CategoryName,
                order = f.OrderSeq,
                published = CsListRequest.Format(f.LastPublishedTime),
                active = f.IsActive,
                created = CsListRequest.Format(f.CreatedDate),
                revised = CsListRequest.Format(f.RevisedDate)
            })));
        }

        // 清單只顯示答案的文字預覽：去掉標籤、還原 HTML 實體、限制長度
        private static string PlainText(string? html)
        {
            var text = WebUtility.HtmlDecode(TagRegex.Replace(html ?? "", " ")).Trim();
            return text.Length > MaxPreviewLength ? text[..MaxPreviewLength] + "…" : text;
        }

        // GET: CS/Faqs/Details/1001
        public async Task<IActionResult> Details(int? id, string? returnUrl)
        {
            if (id == null) return NotFound();

            var faq = await _context.CsFaqs
                .Include(f => f.Category)
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.FaqId == id);

            if (faq == null) return NotFound();
            faq.AnswerHtml = SafeHtml(faq.AnswerHtml);

            // 帶回跳網址（避免 open redirect）
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                ViewBag.ReturnUrl = returnUrl;

            return View(faq);
        }

        // GET: CS/Faqs/Create
        public IActionResult Create()
        {
            ViewData["CategoryId"] = new SelectList(_context.CsFaqCategories.AsNoTracking(), "CategoryId", "CategoryName");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAjax([FromForm] FaqEditVM vm, [FromForm] string? returnUrl = null)
        {
            var (error, form) = await ValidateFormAsync(vm);
            if (error != null)
                return BadRequest(new { message = error });

            // 唯一鍵預檢
            bool dup = await _context.CsFaqs.AnyAsync(x =>
                x.CategoryId == vm.CategoryId && x.OrderSeq == form!.OrderSeq);
            if (dup)
                return Conflict(new { message = "同一分類的排序不可重複。" });

            var now = DateTime.Now;
            var entity = new CsFaq
            {
                Title = form!.Title,
                AnswerHtml = form.AnswerHtml,
                CategoryId = vm.CategoryId,
                OrderSeq = form.OrderSeq,
                IsActive = vm.IsActive,
                LastPublishedTime = vm.IsActive && vm.LastPublishedTime == null
                    ? now
                    : vm.LastPublishedTime,
                CreatedDate = now,
                RevisedDate = now
            };

            _context.CsFaqs.Add(entity);

            foreach (var kw in form.Keywords)
                _context.CsFaqKeywords.Add(new CsFaqKeyword { Faq = entity, Keyword = kw, CreatedDate = now });

            try
            {
                await _context.SaveChangesAsync();

                var redirect = (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                    ? returnUrl
                    : Url.Action(nameof(Index), "Faqs", new { area = "CS" });

                return Ok(new { ok = true, redirectUrl = redirect });
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException sql &&
                                               (sql.Number == 2601 || sql.Number == 2627))
            {
                return Conflict(new { message = "同一分類的排序不可重複。" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "新增 FAQ 失敗");
                return BadRequest(new { message = "新增時發生未預期錯誤，請稍後再試。" });
            }
        }

        // GET: CS/Faqs/Edit/1001
        public async Task<IActionResult> Edit(int? id, string? returnUrl)
        {
            if (id == null) return NotFound();

            var f = await _context.CsFaqs
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.FaqId == id);
            if (f == null) return NotFound();

            var keywords = await _context.CsFaqKeywords
                .AsNoTracking()
                .Where(k => k.FaqId == f.FaqId)
                .OrderBy(k => k.Keyword)
                .Select(k => k.Keyword)
                .ToListAsync();

            var vm = new FaqEditVM
            {
                FaqId = f.FaqId,
                Title = f.Title,
                AnswerHtml = SafeHtml(f.AnswerHtml),
                CategoryId = f.CategoryId,
                OrderSeq = f.OrderSeq,
                LastPublishedTime = f.LastPublishedTime,
                IsActive = f.IsActive,
                Keywords = keywords,
                CreatedDate = f.CreatedDate,
                RevisedDate = f.RevisedDate
            };

            ViewData["CategoryId"] = new SelectList(
                _context.CsFaqCategories.AsNoTracking(),
                "CategoryId", "CategoryName", vm.CategoryId);

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                ViewBag.ReturnUrl = returnUrl;

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditAjax(
            int id,
            [FromForm] FaqEditVM vm,
            [FromForm] bool publishNow = false,
            [FromForm] string? returnUrl = null)
        {
            if (id != vm.FaqId)
                return BadRequest(new { message = "表單識別不一致。" });

            var (error, form) = await ValidateFormAsync(vm);
            if (error != null)
                return BadRequest(new { message = error });

            var db = await _context.CsFaqs.FirstOrDefaultAsync(x => x.FaqId == id);
            if (db == null)
                return NotFound(new { message = "找不到該 FAQ。" });

            // 唯一鍵預檢：同分類排序不可重複
            bool dup = await _context.CsFaqs.AnyAsync(x =>
                x.CategoryId == vm.CategoryId &&
                x.OrderSeq == form!.OrderSeq &&
                x.FaqId != vm.FaqId);
            if (dup)
                return Conflict(new { message = "同一分類的排序不可重複。" });

            var now = DateTime.Now;
            db.Title = form!.Title;
            db.AnswerHtml = form.AnswerHtml;
            db.CategoryId = vm.CategoryId;
            db.OrderSeq = form.OrderSeq;
            db.IsActive = vm.IsActive;

            if (publishNow)
            {
                db.IsActive = true;
                db.LastPublishedTime ??= now;
            }
            else if (db.IsActive && db.LastPublishedTime == null)
            {
                db.LastPublishedTime = now;
            }
            else
            {
                db.LastPublishedTime = vm.LastPublishedTime;
            }

            db.RevisedDate = now;

            // 關鍵字差異同步
            var current = await _context.CsFaqKeywords
                .Where(k => k.FaqId == id)
                .ToListAsync();

            var currentSet = current.Select(k => k.Keyword)
                                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var incomingSet = form.Keywords.ToHashSet(StringComparer.OrdinalIgnoreCase);

            var toAdd = form.Keywords.Where(s => !currentSet.Contains(s))
                .Select(s => new CsFaqKeyword { FaqId = id, Keyword = s, CreatedDate = now })
                .ToList();
            var toDel = current.Where(k => !incomingSet.Contains(k.Keyword)).ToList();

            _context.CsFaqKeywords.RemoveRange(toDel);
            _context.CsFaqKeywords.AddRange(toAdd);

            try
            {
                await _context.SaveChangesAsync();

                var redirect = (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                    ? returnUrl
                    : Url.Action(nameof(Index), "Faqs", new { area = "CS" });

                return Ok(new { ok = true, redirectUrl = redirect });
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException sql &&
                                               (sql.Number == 2601 || sql.Number == 2627))
            {
                return Conflict(new { message = "同一分類的排序不可重複。" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "儲存 FAQ {FaqId} 失敗", id);
                return BadRequest(new { message = "儲存時發生未預期錯誤，請稍後再試。" });
            }
        }

        // GET: CS/Faqs/Delete/1001
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var csFaq = await _context.CsFaqs
                .Include(f => f.Category)
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.FaqId == id);

            if (csFaq == null) return NotFound();

            return View(csFaq);
        }

        // POST: CS/Faqs/Delete/1001
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var csFaq = await _context.CsFaqs.FindAsync(id);
            if (csFaq != null)
            {
                try
                {
                    _context.CsFaqs.Remove(csFaq);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException)
                {
                    TempData["Error"] = "此 FAQ 已被引用，無法刪除。";
                }
            }
            return RedirectToAction(nameof(Index));
        }

        // ========== AJAX Endpoints ==========

        /// <summary>切換 IsActive（從停用→啟用且未發布過時，自動補發布時間）</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id, bool isActive)
        {
            var faq = await _context.CsFaqs.FirstOrDefaultAsync(x => x.FaqId == id);
            if (faq == null)
                return NotFound(new { ok = false, message = "找不到該 FAQ。" });

            bool wasActive = faq.IsActive;
            faq.IsActive = isActive;

            if (!wasActive && isActive && faq.LastPublishedTime == null)
                faq.LastPublishedTime = DateTime.Now;

            faq.RevisedDate = DateTime.Now;

            await _context.SaveChangesAsync();
            return Json(new { ok = true, isActive = faq.IsActive });
        }

        /// <summary>單筆刪除（供列表 AJAX 使用）</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAjax(int id)
        {
            var faq = await _context.CsFaqs.FindAsync(id);
            if (faq == null)
                return NotFound(new { ok = false, message = "找不到該 FAQ。" });

            try
            {
                _context.CsFaqs.Remove(faq);
                await _context.SaveChangesAsync();
                return Json(new { ok = true });
            }
            catch (DbUpdateException)
            {
                return Json(new { ok = false, message = "此 FAQ 已被引用，無法刪除。" });
            }
        }

        /// <summary>多筆刪除（ids[]=1&ids[]=2...，一次最多 100 筆）</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteManyAjax([FromForm] int[] ids)
        {
            if (ids == null || ids.Length == 0)
                return Json(new { ok = false, message = "沒有要刪除的項目。" });
            if (ids.Length > 100)
                return Json(new { ok = false, message = "一次最多刪除 100 筆。" });

            var list = await _context.CsFaqs.Where(f => ids.Contains(f.FaqId)).ToListAsync();
            if (list.Count == 0)
                return Json(new { ok = false, message = "找不到要刪除的項目。" });

            try
            {
                _context.CsFaqs.RemoveRange(list);
                await _context.SaveChangesAsync();
                return Json(new { ok = true, count = list.Count });
            }
            catch (DbUpdateException)
            {
                return Json(new { ok = false, message = "有資料被引用而無法刪除。" });
            }
        }

        // ========== Helpers ==========

        private sealed record FaqForm(string Title, string AnswerHtml, int OrderSeq, List<string> Keywords);

        /// <summary>檢查表單並回傳整理後的值（標題去空白、HTML 過濾、關鍵字去重）</summary>
        private async Task<(string? error, FaqForm? form)> ValidateFormAsync(FaqEditVM vm)
        {
            if (!ModelState.IsValid)
            {
                var firstErr = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage;
                return (string.IsNullOrWhiteSpace(firstErr) ? "資料驗證失敗。" : firstErr, null);
            }

            var title = (vm.Title ?? "").Trim();
            if (title.Length == 0) return ("請輸入標題", null);

            if (vm.OrderSeq is not int orderSeq) return ("請輸入排序", null);

            string html;
            try
            {
                html = HtmlWhitelist.Sanitize(vm.AnswerHtml);
            }
            catch (ArgumentException ex)
            {
                return (ex.Message, null);
            }
            if (WebUtility.HtmlDecode(TagRegex.Replace(html, "")).Trim().Length == 0 && !html.Contains("<img", StringComparison.OrdinalIgnoreCase))
                return ("請輸入答案內容", null);

            if (!await _context.CsFaqCategories.AnyAsync(c => c.CategoryId == vm.CategoryId))
                return ("請選擇分類", null);

            var keywords = (vm.Keywords ?? new List<string>())
                .Select(s => (s ?? "").Trim())
                .Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (keywords.Count > MaxKeywords) return ($"關鍵字最多 {MaxKeywords} 個", null);
            if (keywords.Any(k => k.Length > MaxKeywordLength)) return ($"每個關鍵字最多 {MaxKeywordLength} 字", null);

            return (null, new FaqForm(title, html, orderSeq, keywords));
        }

        private string SafeHtml(string? html)
        {
            try
            {
                return HtmlWhitelist.Sanitize(html);
            }
            catch (ArgumentException)
            {
                return WebUtility.HtmlEncode(html ?? "");
            }
        }
    }
}
