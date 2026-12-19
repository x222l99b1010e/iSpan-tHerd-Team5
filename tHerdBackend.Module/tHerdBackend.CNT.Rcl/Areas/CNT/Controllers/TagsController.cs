using tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels;
using tHerdBackend.CNT.Rcl.Helpers;
using tHerdBackend.Infra; // 你的 DbContext
using tHerdBackend.Infra.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using X.PagedList;
using X.PagedList.Extensions; // 分頁套件

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	[Area("CNT")]
	public class TagsController : Controller
	{
		private const int MaxKeywordLength = 100;
		private const int MaxPageSize = 100;
		private const int MaxPageNumber = 100_000;
		private const int MaxRevisorLength = 50; // CNT_Tag.Revisor nvarchar(50)

		private readonly tHerdDBContext _db;
		public TagsController(tHerdDBContext db)
		{
			_db = db;
		}

		// 異動者：登入的後台帳號（沒有名稱時才用 Admin），長度不超過欄位上限
		private string CurrentRevisor()
		{
			var name = User.Identity?.Name;
			if (string.IsNullOrWhiteSpace(name)) return "Admin";
			return name.Length <= MaxRevisorLength ? name : name[..MaxRevisorLength];
		}

		// GET: CNT/Tags
		public IActionResult Index(string keyword, string status, int? page, int pageSize = 10,
			string sortField = "TagId", string sortOrder = "desc")
		{
			var query = _db.CntTags.AsQueryable();

			// 每頁筆數與頁碼設上限，關鍵字去空白並限長度
			pageSize = pageSize is > 0 and <= MaxPageSize ? pageSize : 10;
			keyword = (keyword ?? "").Trim();
			if (keyword.Length > MaxKeywordLength) keyword = keyword[..MaxKeywordLength];

			// 關鍵字搜尋
			if (keyword.Length > 0)
			{
				query = query.Where(t => t.TagName.Contains(keyword));
			}

			// 狀態篩選
			if (!string.IsNullOrEmpty(status))
			{
				if (status == "active")
					query = query.Where(t => t.IsActive);
				else if (status == "inactive")
					query = query.Where(t => !t.IsActive);
			}

			// 分頁處理
			int pageNumber = Math.Clamp(page ?? 1, 1, MaxPageNumber);

			// ↕ 排序（表頭點選；同值時再依 ID 新到舊）
			var asc = sortOrder == "asc";
			IOrderedQueryable<CntTag> ordered = sortField switch
			{
				"TagName" => asc ? query.OrderBy(t => t.TagName) : query.OrderByDescending(t => t.TagName),
				"IsActive" => asc ? query.OrderBy(t => t.IsActive) : query.OrderByDescending(t => t.IsActive),
				"RevisedDate" => asc ? query.OrderBy(t => t.RevisedDate) : query.OrderByDescending(t => t.RevisedDate),
				_ => asc ? query.OrderBy(t => t.TagId) : query.OrderByDescending(t => t.TagId)
			};

			var pagedList = ordered
				.ThenByDescending(t => t.TagId)
				.Select(t => new TagListVM
				{
					TagId = t.TagId,
					TagName = t.TagName,
					IsActive = t.IsActive,
					Revisor = t.Revisor,
					RevisedDate = t.RevisedDate
				})
				.ToPagedList(pageNumber, pageSize);

			// 傳遞給 View
			ViewBag.Keyword = keyword;
			ViewBag.PageSize = pageSize;
			ViewBag.Status = status;
			ViewBag.SortField = sortField;
			ViewBag.SortOrder = sortOrder;

			// ⭐ 顯示中文狀態名稱
			ViewBag.StatusName = status switch
			{
				"active" => "啟用",
				"inactive" => "停用",
				_ => ""
			};

			// 頁碼超出範圍（例如刪掉最後一頁的最後一筆）→ 改到最後一頁
			if (pagedList.PageCount > 0 && pageNumber > pagedList.PageCount)
				return Redirect(ListQuery.Page(HttpContext, pagedList.PageCount));

			ListReturnUrl.Remember(HttpContext, "Tags");
			return View(pagedList);
		}



		// GET: CNT/Tags/Create
		public IActionResult Create()
		{
			return View();
		}

		// POST: CNT/Tags/Create
		[HttpPost]
		[ValidateAntiForgeryToken]
		public IActionResult Create(TagEditVM model)
		{
			model.TagName = (model.TagName ?? "").Trim();
			if (model.TagName.Length == 0)
				ModelState.AddModelError(nameof(model.TagName), "請輸入標籤名稱");
			if (!ModelState.IsValid) return View(model);

			// 檢查是否已存在相同名稱（不區分大小寫）
			bool exists = _db.CntTags
							 .Any(t => t.TagName == model.TagName);
			if (exists)
			{
				ModelState.AddModelError("TagName", "已存在相同名稱的標籤");
				return View(model);
			}

			var tag = new CntTag
			{
				TagName = model.TagName,
				IsActive = model.IsActive,
				Revisor = CurrentRevisor(),
				RevisedDate = DateTime.Now
			};

			_db.CntTags.Add(tag);
			try
			{
				_db.SaveChanges();
			}
			catch (DbUpdateException)
			{
				// 兩個人同時新增同名標籤時，資料庫的唯一索引會擋下後面那一筆
				ModelState.AddModelError("TagName", "已存在相同名稱的標籤");
				return View(model);
			}

			TempData["Msg"] = "標籤新增成功";
			// 新標籤排在最前面 → 回列表第一頁並標示這一筆
			return Redirect(ListReturnUrl.Build(HttpContext, Url, "Tags", tag.TagId, firstPage: true));
		}


		// GET: CNT/Tags/Edit/5
		public IActionResult Edit(int id)
		{
			var tag = _db.CntTags.Find(id);
			if (tag == null) return NotFound();

			var vm = new TagEditVM
			{
				TagId = tag.TagId,
				TagName = tag.TagName,
				IsActive = tag.IsActive,
				Revisor = tag.Revisor
			};

			return View(vm);
		}

		// POST: CNT/Tags/Edit/5
		[HttpPost]
		[ValidateAntiForgeryToken]
		public IActionResult Edit(TagEditVM model)
		{
			model.TagName = (model.TagName ?? "").Trim();
			if (model.TagName.Length == 0)
				ModelState.AddModelError(nameof(model.TagName), "請輸入標籤名稱");
			if (!ModelState.IsValid) return View(model);

			bool exists = _db.CntTags
							 .Any(t => t.TagName == model.TagName && t.TagId != model.TagId);
			if (exists)
			{
				ModelState.AddModelError("TagName", "已存在相同名稱的標籤");
				return View(model);
			}

			var tag = _db.CntTags.Find(model.TagId);
			if (tag == null) return NotFound();

			tag.TagName = model.TagName;
			tag.IsActive = model.IsActive;
			tag.Revisor = CurrentRevisor();
			tag.RevisedDate = DateTime.Now;

			try
			{
				_db.SaveChanges();
			}
			catch (DbUpdateException)
			{
				ModelState.AddModelError("TagName", "已存在相同名稱的標籤");
				return View(model);
			}

			TempData["Msg"] = "標籤更新成功";
			return Redirect(ListReturnUrl.Build(HttpContext, Url, "Tags", model.TagId));
		}


		//[HttpPost]
		//[ValidateAntiForgeryToken]
		//public IActionResult ToggleActive(int id, bool isActive)
		//{
		//	var tag = _db.CntTags.Find(id);
		//	if (tag == null)
		//	{
		//		return Json(new { success = false, message = "找不到標籤" });
		//	}

		//	tag.IsActive = isActive;
		//	tag.Revisor = User.Identity?.Name ?? "System";
		//	tag.RevisedDate = DateTime.Now;

		//	_db.SaveChanges();

		//	return Json(new { success = true, message = $"標籤「{tag.TagName}」已{(isActive ? "啟用" : "停用")}" });
		//}

		// GET: CNT/Tags/Details/5
		public IActionResult Details(int id)
		{
			var tag = _db.CntTags
				.Where(t => t.TagId == id)
				.Select(t => new TagDetailVM
				{
					TagId = t.TagId,
					TagName = t.TagName,
					IsActive = t.IsActive,
					Revisor = t.Revisor,
					RevisedDate = t.RevisedDate,
					BoundPages = _db.CntPageTags
									.Where(pt => pt.TagId == id)
									.Select(pt => pt.Page.Title)
									.ToList()
				})
				.FirstOrDefault();

			if (tag == null) return NotFound();

			return View(tag);
		}

		// GET: CNT/Tags/Delete/5
		public IActionResult Delete(int id)
		{
			var tag = _db.CntTags.FirstOrDefault(t => t.TagId == id);
			if (tag == null) return NotFound();

			var vm = new TagDeleteVM
			{
				TagId = tag.TagId,
				TagName = tag.TagName,
				IsActive = tag.IsActive,
				BoundPages = _db.CntPageTags
								.Where(pt => pt.TagId == id)
								.Select(pt => pt.Page.Title)
								.ToList(),
				BoundProductCount = _db.CntProductTags.Count(pt => pt.TagId == id)
			};

			return View(vm);
		}

		// POST: CNT/Tags/DeleteConfirmed/5
		[HttpPost, ActionName("DeleteConfirmed")]
		[ValidateAntiForgeryToken]
		public IActionResult DeleteConfirmed(int tagId)
		{
			var tag = _db.CntTags.Find(tagId);
			if (tag == null) return NotFound();

			// 商品標籤（CNT_ProductTag）對標籤是「連動刪除」：標籤一刪，綁在上面的商品標籤全部跟著消失，所以也要擋
			var productCount = _db.CntProductTags.Count(pt => pt.TagId == tagId);
			bool hasBound = productCount > 0 || _db.CntPageTags.Any(pt => pt.TagId == tagId);
			if (hasBound)
			{
				var vm = new TagDeleteVM
				{
					TagId = tag.TagId,
					TagName = tag.TagName,
					IsActive = tag.IsActive,
					BoundPages = _db.CntPageTags
									.Where(pt => pt.TagId == tagId)
									.Select(pt => pt.Page.Title)
									.ToList(),
					BoundProductCount = productCount
				};
				ModelState.AddModelError("", "無法刪除：此標籤仍被文章或商品使用");
				return View("Delete", vm);
			}

			_db.CntTags.Remove(tag);
			_db.SaveChanges();

			TempData["Msg"] = "標籤已刪除";
			return Redirect(ListReturnUrl.Build(HttpContext, Url, "Tags"));
		}


	}
}
