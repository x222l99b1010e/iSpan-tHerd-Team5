using tHerdBackend.CS.Rcl.Areas.CS.Utils;
using tHerdBackend.CS.Rcl.Areas.CS.ViewModels;
using tHerdBackend.Infra.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace tHerdBackend.CS.Rcl.Areas.CS.Controllers
{
    [Area("CS")]
    public class FaqKeywordsController : Controller
    {
        private readonly tHerdDBContext _context;

        public FaqKeywordsController(tHerdDBContext context)
        {
            _context = context;
        }

        public IActionResult Index() => View();

        // 清單資料（DataTables 伺服器分頁）。同名關鍵字合併成一列
        [HttpGet]
        public async Task<IActionResult> GetList([FromQuery] CsListRequest request)
        {
            var query = _context.CsFaqKeywords.AsNoTracking();
            var keyword = request.CleanKeyword();
            if (keyword != null)
            {
                // 先找出符合的關鍵字，再取整組，才不會漏掉同名關鍵字的其他 FAQ
                var matched = query
                    .Where(k => k.Keyword.Contains(keyword) || k.Faq.Title.Contains(keyword))
                    .Select(k => k.Keyword);
                query = query.Where(k => matched.Contains(k.Keyword));
            }

            var groups = query
                .GroupBy(k => k.Keyword)
                .Select(g => new { Keyword = g.Key, Id = g.Max(k => k.KeywordId), Created = g.Min(k => k.CreatedDate) });

            var total = await groups.CountAsync();

            var asc = request.Ascending;
            var ordered = request.Sort == "created"
                ? groups.OrderByDirection(g => g.Created, asc).ThenBy(g => g.Keyword)
                : groups.OrderByDirection(g => g.Keyword, request.Sort != "keyword" || asc);

            var page = await ordered.Skip(request.Skip).Take(request.Take).ToListAsync();

            // 本頁關鍵字對應的 FAQ 一次查回
            var names = page.Select(g => g.Keyword).ToList();
            var faqs = (await _context.CsFaqKeywords.AsNoTracking()
                    .Where(k => names.Contains(k.Keyword))
                    .Select(k => new { k.Keyword, k.FaqId, k.Faq.Title })
                    .ToListAsync())
                .ToLookup(x => x.Keyword, StringComparer.OrdinalIgnoreCase);

            return Json(request.Result(total, page.Select(g => new
            {
                id = g.Id,
                keyword = g.Keyword,
                created = CsListRequest.Format(g.Created),
                faqs = faqs[g.Keyword].OrderBy(f => f.Title).Select(f => new { id = f.FaqId, title = f.Title })
            })));
        }



        // =============== Details ===============
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var key = await _context.CsFaqKeywords
                .AsNoTracking()
                .Where(k => k.KeywordId == id)
                .Select(k => k.Keyword)
                .FirstOrDefaultAsync();
            if (key == null) return NotFound();

            var vm = await _context.CsFaqKeywords
                .AsNoTracking()
                .Where(k => k.Keyword == key)
                .Select(k => new
                {
                    k.KeywordId,
                    k.Keyword,
                    k.CreatedDate,
                    k.FaqId,
                    FaqTitle = k.Faq.Title
                })
                .GroupBy(x => x.Keyword)
                .Select(g => new FaqKeywordListVM
                {
                    KeywordId = g.Max(x => x.KeywordId),
                    Keyword = g.Key,
                    CreatedDate = g.Min(x => x.CreatedDate),
                    Faqs = g.OrderBy(x => x.FaqTitle)
                            .Select(x => new FaqRefVM { FaqId = x.FaqId, Title = x.FaqTitle })
                            .ToList()
                })
                .FirstAsync();

            return View(vm);
        }


        // =============== Create ===============
        public IActionResult Create()
        {
            ViewBag.FaqId = new SelectList(_context.CsFaqs.AsNoTracking().OrderBy(f => f.Title), "FaqId", "Title");
            return View(new FaqKeywordEditVM());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(FaqKeywordEditVM vm)
        {
            if (!await _context.CsFaqs.AnyAsync(f => f.FaqId == vm.FaqId))
                ModelState.AddModelError(nameof(vm.FaqId), "請選擇 FAQ");
            if (!ModelState.IsValid)
            {
                ViewBag.FaqId = new SelectList(_context.CsFaqs.AsNoTracking().OrderBy(f => f.Title), "FaqId", "Title", vm.FaqId);
                return View(vm);
            }

            // -> 伺服器端去除空白並做唯一性檢查（同一 FAQ 下不得重複）
            var keyword = (vm.Keyword ?? string.Empty).Trim();
            var exists = await _context.CsFaqKeywords
                .AsNoTracking()
                .AnyAsync(k => k.FaqId == vm.FaqId && k.Keyword == keyword);

            if (exists)
            {
                ModelState.AddModelError(nameof(vm.Keyword), "此 FAQ 已存在相同關鍵字。");
                ViewBag.FaqId = new SelectList(_context.CsFaqs.AsNoTracking().OrderBy(f => f.Title), "FaqId", "Title", vm.FaqId);
                return View(vm);
            }

            var entity = new CsFaqKeyword
            {
                FaqId = vm.FaqId,
                Keyword = keyword,
                CreatedDate = DateTime.Now
            };

            _context.CsFaqKeywords.Add(entity);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // =============== Edit ===============
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var entity = await _context.CsFaqKeywords.AsNoTracking().FirstOrDefaultAsync(k => k.KeywordId == id);
            if (entity == null) return NotFound();

            var vm = new FaqKeywordEditVM
            {
                KeywordId = entity.KeywordId,
                FaqId = entity.FaqId,
                Keyword = entity.Keyword
            };

            ViewBag.FaqId = new SelectList(_context.CsFaqs.AsNoTracking().OrderBy(f => f.Title), "FaqId", "Title", vm.FaqId);
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, FaqKeywordEditVM vm)
        {
            if (id != vm.KeywordId) return NotFound();
            if (!await _context.CsFaqs.AnyAsync(f => f.FaqId == vm.FaqId))
                ModelState.AddModelError(nameof(vm.FaqId), "請選擇 FAQ");

            if (!ModelState.IsValid)
            {
                ViewBag.FaqId = new SelectList(_context.CsFaqs.AsNoTracking().OrderBy(f => f.Title), "FaqId", "Title", vm.FaqId);
                return View(vm);
            }

            var entity = await _context.CsFaqKeywords.FirstOrDefaultAsync(k => k.KeywordId == id);
            if (entity == null) return NotFound();

            var keyword = (vm.Keyword ?? string.Empty).Trim();

            // 編輯時也做唯一性檢查（排除自己）
            var exists = await _context.CsFaqKeywords
                .AsNoTracking()
                .AnyAsync(k => k.KeywordId != id && k.FaqId == vm.FaqId && k.Keyword == keyword);

            if (exists)
            {
                ModelState.AddModelError(nameof(vm.Keyword), "此 FAQ 已存在相同關鍵字。");
                ViewBag.FaqId = new SelectList(_context.CsFaqs.AsNoTracking().OrderBy(f => f.Title), "FaqId", "Title", vm.FaqId);
                return View(vm);
            }

            entity.FaqId = vm.FaqId;
            entity.Keyword = keyword;

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // =============== Delete（傳統頁面版） ===============
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var key = await _context.CsFaqKeywords
                .AsNoTracking()
                .Where(k => k.KeywordId == id)
                .Select(k => k.Keyword)
                .FirstOrDefaultAsync();
            if (key == null) return NotFound();

            var vm = await _context.CsFaqKeywords
                .AsNoTracking()
                .Where(k => k.Keyword == key)
                .Select(k => new
                {
                    k.KeywordId,
                    k.Keyword,
                    k.CreatedDate,
                    k.FaqId,
                    FaqTitle = k.Faq.Title
                })
                .GroupBy(x => x.Keyword)
                .Select(g => new FaqKeywordListVM
                {
                    KeywordId = g.Max(x => x.KeywordId),
                    Keyword = g.Key,
                    CreatedDate = g.Min(x => x.CreatedDate),
                    Faqs = g.OrderBy(x => x.FaqTitle)
                            .Select(x => new FaqRefVM { FaqId = x.FaqId, Title = x.FaqTitle })
                            .ToList()
                })
                .FirstAsync();

            return View(vm);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            _context.CsFaqKeywords.RemoveRange(await SameKeywordRowsAsync(new[] { id }));
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // =============== AJAX：單筆刪除 ===============
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAjax(int id)
        {
            var rows = await SameKeywordRowsAsync(new[] { id });
            if (rows.Count == 0) return NotFound(new { ok = false, message = "找不到關鍵字" });

            try
            {
                _context.CsFaqKeywords.RemoveRange(rows);
                await _context.SaveChangesAsync();
                return Json(new { ok = true });
            }
            catch (DbUpdateException)
            {
                return Json(new { ok = false, message = "關鍵字被引用或重複，無法刪除" });
            }
        }

        // =============== AJAX：批次刪除 ===============
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteManyAjax([FromForm] int[] ids)
        {
            if (ids == null || ids.Length == 0)
                return Json(new { ok = false, message = "沒有要刪除的項目" });
            if (ids.Length > 100)
                return Json(new { ok = false, message = "一次最多刪除 100 筆" });

            var list = await SameKeywordRowsAsync(ids);

            if (list.Count == 0)
                return Json(new { ok = false, message = "找不到要刪除的項目" });

            try
            {
                _context.CsFaqKeywords.RemoveRange(list);
                await _context.SaveChangesAsync();
                return Json(new { ok = true, count = list.Count });
            }
            catch (DbUpdateException)
            {
                return Json(new { ok = false, message = "部分項目被引用或重複，無法刪除" });
            }
        }

        // 清單上的一列是一個關鍵字，刪除時連同掛在其他 FAQ 的同名關鍵字一起刪
        private Task<List<CsFaqKeyword>> SameKeywordRowsAsync(int[] ids)
        {
            var names = _context.CsFaqKeywords
                .Where(k => ids.Contains(k.KeywordId))
                .Select(k => k.Keyword);
            return _context.CsFaqKeywords.Where(k => names.Contains(k.Keyword)).ToListAsync();
        }

        private bool CsFaqKeywordExists(int id)
            => _context.CsFaqKeywords.Any(e => e.KeywordId == id);

    }
}
