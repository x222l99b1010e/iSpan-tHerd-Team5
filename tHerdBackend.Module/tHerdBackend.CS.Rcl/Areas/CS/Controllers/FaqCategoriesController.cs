using tHerdBackend.Infra.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.CS.Rcl.Areas.CS.Utils;
using tHerdBackend.CS.Rcl.Areas.CS.ViewModels;

namespace tHerdBackend.CS.Rcl.Areas.CS.Controllers
{
    [Area("CS")]
    public class FaqCategoriesController : Controller
    {
        private readonly tHerdDBContext _context;

        public FaqCategoriesController(tHerdDBContext context)
        {
            _context = context;
        }

        public IActionResult Index() => View();

        // 清單資料（DataTables 伺服器分頁）
        [HttpGet]
        public async Task<IActionResult> GetList([FromQuery] CsListRequest request)
        {
            var query = _context.CsFaqCategories.AsNoTracking();
            var keyword = request.CleanKeyword();
            if (keyword != null)
            {
                query = query.Where(c => c.CategoryName.Contains(keyword)
                    || (c.ParentCategory != null && c.ParentCategory.CategoryName.Contains(keyword)));
            }

            var total = await query.CountAsync();

            var asc = request.Ascending;
            var ordered = request.Sort switch
            {
                "name" => query.OrderByDirection(c => c.CategoryName, asc),
                "parent" => query.OrderByDirection(c => c.ParentCategory!.CategoryName, asc),
                "faqs" => query.OrderByDirection(c => _context.CsFaqs.Count(f => f.CategoryId == c.CategoryId), asc),
                "order" => query.OrderByDirection(c => c.OrderSeq, asc).ThenBy(c => c.CategoryName),
                "created" => query.OrderByDirection(c => c.CreatedDate, asc),
                "revised" => query.OrderByDirection(c => c.RevisedDate, asc),
                _ => query.OrderBy(c => c.OrderSeq).ThenBy(c => c.CategoryName)
            };

            var page = await ordered
                .ThenByDescending(c => c.CategoryId)
                .Skip(request.Skip)
                .Take(request.Take)
                .Select(c => new
                {
                    c.CategoryId,
                    c.CategoryName,
                    Parent = c.ParentCategory != null ? c.ParentCategory.CategoryName : null,
                    c.OrderSeq,
                    c.IsActive,
                    c.CreatedDate,
                    c.RevisedDate,
                    ActiveFaqs = _context.CsFaqs.Count(f => f.CategoryId == c.CategoryId && f.IsActive),
                    TotalFaqs = _context.CsFaqs.Count(f => f.CategoryId == c.CategoryId)
                })
                .ToListAsync();

            return Json(request.Result(total, page.Select(c => new
            {
                id = c.CategoryId,
                name = c.CategoryName,
                parent = c.Parent,
                order = c.OrderSeq,
                active = c.IsActive,
                activeFaqs = c.ActiveFaqs,
                totalFaqs = c.TotalFaqs,
                created = CsListRequest.Format(c.CreatedDate),
                revised = CsListRequest.Format(c.RevisedDate)
            })));
        }

        // ===== AJAX：切換啟用/停用 =====
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id, bool isActive)
        {
            var cat = await _context.CsFaqCategories.FindAsync(id);
            if (cat == null) return NotFound(new { ok = false, message = "找不到分類" });

            cat.IsActive = isActive;
            cat.RevisedDate = DateTime.Now;
            await _context.SaveChangesAsync();
            return Json(new { ok = true });
        }

        // ===== AJAX：更新排序 =====
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOrder(int id, int orderSeq)
        {
            var cat = await _context.CsFaqCategories.FindAsync(id);
            if (cat == null) return NotFound(new { ok = false, message = "找不到分類" });

            if (orderSeq < 0) orderSeq = 0;
            cat.OrderSeq = orderSeq;
            cat.RevisedDate = DateTime.Now;
            await _context.SaveChangesAsync();
            return Json(new { ok = true, order = cat.OrderSeq });
        }

        // ===== AJAX：單筆刪除 =====
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAjax(int id)
        {
            var cat = await _context.CsFaqCategories.FindAsync(id);
            if (cat == null) return NotFound(new { ok = false, message = "找不到分類" });

            try
            {
                _context.CsFaqCategories.Remove(cat);
                await _context.SaveChangesAsync();
                return Json(new { ok = true });
            }
            catch (DbUpdateException)
            {
                return Json(new { ok = false, message = "分類被引用或有子分類，無法刪除" });
            }
        }

        // ===== AJAX：批次刪除 =====
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteManyAjax([FromForm] int[] ids)
        {
            if (ids == null || ids.Length == 0)
                return Json(new { ok = false, message = "沒有要刪除的項目" });
            if (ids.Length > 100)
                return Json(new { ok = false, message = "一次最多刪除 100 筆" });

            var list = await _context.CsFaqCategories
                                     .Where(c => ids.Contains(c.CategoryId))
                                     .ToListAsync();
            if (list.Count == 0)
                return Json(new { ok = false, message = "找不到要刪除的項目" });

            try
            {
                _context.CsFaqCategories.RemoveRange(list);
                await _context.SaveChangesAsync();
                return Json(new { ok = true, count = list.Count });
            }
            catch (DbUpdateException)
            {
                return Json(new { ok = false, message = "部分分類被引用或有子分類，無法刪除" });
            }
        }

        // ===== Scaffold 預設頁（保留） =====

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var csFaqCategory = await _context.CsFaqCategories
                .Include(c => c.ParentCategory)
                .FirstOrDefaultAsync(m => m.CategoryId == id);
            if (csFaqCategory == null) return NotFound();

            return View(csFaqCategory);
        }

        public IActionResult Create()
        {
            ViewData["ParentCategoryId"] = new SelectList(_context.CsFaqCategories, "CategoryId", "CategoryName");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("CategoryId,ParentCategoryId,CategoryName,OrderSeq,IsActive")] CsFaqCategory cat)
        {
            await ValidateCategoryAsync(cat, null);
            if (!ModelState.IsValid)
            {
                ViewData["ParentCategoryId"] = new SelectList(_context.CsFaqCategories, "CategoryId", "CategoryName", cat.ParentCategoryId);
                return View(cat);
            }

            cat.CategoryId = 0;
            cat.CategoryName = cat.CategoryName.Trim();
            cat.CreatedDate = DateTime.Now;
            cat.RevisedDate = null;

            _context.Add(cat);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var cat = await _context.CsFaqCategories.FindAsync(id);
            if (cat == null) return NotFound();

            ViewData["ParentCategoryId"] = new SelectList(_context.CsFaqCategories, "CategoryId", "CategoryName", cat.ParentCategoryId);
            return View(cat);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("CategoryId,ParentCategoryId,CategoryName,OrderSeq,IsActive,CreatedDate")] CsFaqCategory input)
        {
            if (id != input.CategoryId) return NotFound();

            await ValidateCategoryAsync(input, id);
            if (!ModelState.IsValid)
            {
                ViewData["ParentCategoryId"] = new SelectList(_context.CsFaqCategories, "CategoryId", "CategoryName", input.ParentCategoryId);
                return View(input);
            }

            var db = await _context.CsFaqCategories.FirstOrDefaultAsync(x => x.CategoryId == id);
            if (db == null) return NotFound();

            db.ParentCategoryId = input.ParentCategoryId;
            db.CategoryName = input.CategoryName.Trim();
            db.OrderSeq = input.OrderSeq;
            db.IsActive = input.IsActive;
            db.RevisedDate = DateTime.Now;

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var cat = await _context.CsFaqCategories
                .Include(c => c.ParentCategory)
                .FirstOrDefaultAsync(m => m.CategoryId == id);
            if (cat == null) return NotFound();

            return View(cat);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var cat = await _context.CsFaqCategories.FindAsync(id);
            if (cat != null)
            {
                try
                {
                    _context.CsFaqCategories.Remove(cat);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException)
                {
                    TempData["Error"] = "分類被引用或有子分類，無法刪除";
                }
            }
            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// 名稱必填且最多 100 字；排序不可為負；上層分類必須存在，
        /// 不可是自己，也不可是自己的子孫（避免形成循環）。
        /// </summary>
        private async Task ValidateCategoryAsync(CsFaqCategory cat, int? selfId)
        {
            var name = cat.CategoryName?.Trim() ?? "";
            if (name.Length == 0)
                ModelState.AddModelError(nameof(cat.CategoryName), "請輸入分類名稱");
            else if (name.Length > 100)
                ModelState.AddModelError(nameof(cat.CategoryName), "分類名稱最長 100 字");
            cat.CategoryName = name;

            if (cat.OrderSeq < 0)
                ModelState.AddModelError(nameof(cat.OrderSeq), "排序需為 0 以上整數");

            if (cat.ParentCategoryId is not int parentId) return;

            if (selfId.HasValue && parentId == selfId.Value)
            {
                ModelState.AddModelError(nameof(cat.ParentCategoryId), "上層分類不可是自己");
                return;
            }

            // 一次讀出全部分類的上層關係，沿著上層往上走，最多走分類數那麼多步
            var parents = await _context.CsFaqCategories.AsNoTracking()
                .Select(c => new { c.CategoryId, c.ParentCategoryId })
                .ToDictionaryAsync(c => c.CategoryId, c => c.ParentCategoryId);

            if (!parents.ContainsKey(parentId))
            {
                ModelState.AddModelError(nameof(cat.ParentCategoryId), "上層分類不存在");
                return;
            }

            if (!selfId.HasValue) return;
            int? cursor = parentId;
            for (var steps = 0; cursor.HasValue && steps <= parents.Count; steps++)
            {
                if (cursor.Value == selfId.Value)
                {
                    ModelState.AddModelError(nameof(cat.ParentCategoryId), "上層分類不可是自己的子分類");
                    return;
                }
                cursor = parents.TryGetValue(cursor.Value, out var next) ? next : null;
            }
        }
    }
}
