using tHerdBackend.CNT.Rcl.Areas.CNT.Services;
using tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels;
using tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels.Enums;
using tHerdBackend.CNT.Rcl.Helpers;
using tHerdBackend.Infra.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.Exceptions;
using System;
using System.Linq;
using X.PagedList;
using X.PagedList.Extensions;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	[Area("CNT")]
	public class PagesController : Controller
	{
		private readonly tHerdDBContext _db;
		private readonly PageDeletionService _pageDeletionService;
		private readonly ILogger<PagesController> _logger;
		private const int HomePageTypeId = 1000;
		private const string DeletedStatus = "9"; // 後台的軟刪除只改 Status，IsDeleted 欄位沒人設
		private const int MaxTagsPerPage = 20;
		private const int MaxKeywordLength = 100;
		private const int MaxPageSize = 100;
		private const int MaxPageNumber = 100_000;

		public PagesController(tHerdDBContext db, ILogger<PagesController> logger)
		{
			_db = db;
			_logger = logger;
			_pageDeletionService = new PageDeletionService(_db);
		}

		// ======================================
		// 共用：新增、修改文章的伺服器端檢查（錯誤寫進 ModelState）
		// existing = 修改時的原文章（新增時為 null）
		// ======================================
		private void ValidatePageModel(PageEditVM model, CntPage? existing)
		{
			// 標題長度由 PageEditVM 的 StringLength 擋；這裡只處理去空白後變空的情況
			model.Title = (model.Title ?? "").Trim();
			if (model.Title.Length == 0 && ModelState[nameof(model.Title)]?.Errors.Count is null or 0)
				ModelState.AddModelError(nameof(model.Title), "標題必填");

			// 狀態下拉不含「刪除」，直接送出的話要擋下（刪除要走刪除功能，才會一併清掉排程）
			if (model.Status == PageStatus.Deleted)
				ModelState.AddModelError(nameof(model.Status), "請使用「刪除」功能把文章移到回收桶");

			if (!_db.CntPageTypes.Any(pt => pt.PageTypeId == model.PageTypeId))
				ModelState.AddModelError(nameof(model.PageTypeId), "請選擇文章分類");
			else if (existing != null && (existing.PageTypeId == HomePageTypeId) != (model.PageTypeId == HomePageTypeId))
				ModelState.AddModelError(nameof(model.PageTypeId), "首頁與一般文章的分類不能互相轉換");

			// 標籤：去重，必須存在而且啟用中（首頁可以不選）
			var tagIds = (model.SelectedTagIds ?? new List<int>()).Distinct().ToList();
			model.SelectedTagIds = tagIds;
			if (tagIds.Count > MaxTagsPerPage)
			{
				ModelState.AddModelError(nameof(model.SelectedTagIds), $"標籤最多 {MaxTagsPerPage} 個");
			}
			else if (tagIds.Count > 0)
			{
				var valid = _db.CntTags.Count(t => tagIds.Contains(t.TagId) && t.IsActive);
				if (valid != tagIds.Count)
					ModelState.AddModelError(nameof(model.SelectedTagIds), "選到不存在或已停用的標籤");
			}
			else if (model.PageTypeId != HomePageTypeId)
			{
				ModelState.AddModelError(nameof(model.SelectedTagIds), "標籤必填");
			}
		}

		// ======================================
		// ✅ 共用：處理 PublishedDate (發佈 / 草稿)
		// ======================================
		private void HandlePublishedDate(CntPage pageEntity, PageEditVM model)
		{
			// 如果設定為「已發佈」，且之前未發佈 → 設為現在
			if (model.Status == PageStatus.Published)
			{
				if (pageEntity.PublishedDate == null)
					pageEntity.PublishedDate = DateTime.Now;
			}
			// 如果改為「草稿」 → 清空 PublishedDate (依你選擇)
			else if (model.Status == PageStatus.Draft)
			{
				pageEntity.PublishedDate = null;
			}
		}

		// ================================
		// 共用方法：狀態下拉選單
		// ================================
		private IEnumerable<SelectListItem> GetStatusSelectList(PageStatus? selected = null, bool includeAll = false, bool includeDeleted = false)
		{
			var items = Enum.GetValues(typeof(PageStatus))
				.Cast<PageStatus>()
				.Where(s => includeDeleted || s != PageStatus.Deleted)
				.Select(s => new SelectListItem
				{
					Text = s switch
					{
						PageStatus.Draft => "草稿",
						PageStatus.Published => "已發佈",
						PageStatus.Archived => "封存",
						PageStatus.Deleted => "刪除",
						_ => "未知"
					},
					Value = ((int)s).ToString(),
					Selected = selected.HasValue && s == selected.Value
				}).ToList();

			if (includeAll)
				items.Insert(0, new SelectListItem("全部狀態", "", selected == null));

			return items;
		}

		// ================================
		// 共用方法：分類下拉選單
		// ================================
		private IEnumerable<SelectListItem> GetPageTypeSelectList(int? selected = null, bool includeAll = false)
		{
			var items = _db.CntPageTypes
				.OrderBy(pt => pt.TypeName)
				.Select(pt => new SelectListItem
				{
					Text = pt.TypeName,
					Value = pt.PageTypeId.ToString(),
					Selected = selected.HasValue && pt.PageTypeId == selected.Value
				}).ToList();

			if (includeAll)
				items.Insert(0, new SelectListItem("全部分類", "", !selected.HasValue));

			return items;
		}

		// ======================================
		// 文章列表 (Index)
		// ======================================
		public IActionResult Index(int? page, string keyword, string status, int pageSize = 10, int? pageTypeId = null,
			string sortField = "CreatedDate", string sortOrder = "desc")
		{
			int pageNumber = Math.Clamp(page ?? 1, 1, MaxPageNumber);
			pageSize = pageSize is > 0 and <= MaxPageSize ? pageSize : 8;
			keyword = (keyword ?? "").Trim();
			if (keyword.Length > MaxKeywordLength) keyword = keyword[..MaxKeywordLength];

			var query = _db.CntPages.Where(p => p.Status != ((int)PageStatus.Deleted).ToString());

			// 🔍 關鍵字
			if (!string.IsNullOrWhiteSpace(keyword))
			{
				if (int.TryParse(keyword, out int idValue))
					query = query.Where(p => p.PageId == idValue || p.Title.Contains(keyword));
				else
					query = query.Where(p => p.Title.Contains(keyword));
			}

			// 🎯 狀態
			if (!string.IsNullOrWhiteSpace(status))
				query = query.Where(p => p.Status == status);

			// 🗂 分類
			if (pageTypeId.HasValue && pageTypeId.Value > 0)
				query = query.Where(p => p.PageTypeId == pageTypeId.Value);

			// ↕ 排序（表頭點選；同值時再依 ID 新到舊，翻頁才不會跳動）
			var asc = sortOrder == "asc";
			IOrderedQueryable<CntPage> ordered = sortField switch
			{
				"PageId" => asc ? query.OrderBy(p => p.PageId) : query.OrderByDescending(p => p.PageId),
				"Title" => asc ? query.OrderBy(p => p.Title) : query.OrderByDescending(p => p.Title),
				"PageType" => asc ? query.OrderBy(p => p.PageType.TypeName) : query.OrderByDescending(p => p.PageType.TypeName),
				"Status" => asc ? query.OrderBy(p => p.Status) : query.OrderByDescending(p => p.Status),
				"RevisedDate" => asc ? query.OrderBy(p => p.RevisedDate) : query.OrderByDescending(p => p.RevisedDate),
				_ => asc ? query.OrderBy(p => p.CreatedDate) : query.OrderByDescending(p => p.CreatedDate)
			};

			var pages = ordered
				.ThenByDescending(p => p.PageId)
				.Select(p => new PageListVM
				{
					PageId = p.PageId,
					Title = p.Title,
					Status = (PageStatus)int.Parse(p.Status),
					CreatedDate = p.CreatedDate,
					RevisedDate = p.RevisedDate,
					PageTypeName = _db.CntPageTypes
								.Where(pt => pt.PageTypeId == p.PageTypeId)
								.Select(pt => pt.TypeName)
								.FirstOrDefault() ?? "未知類別"
				});

			// ViewBag for 篩選 UI
			var statusItems = GetStatusSelectList(null, includeAll: true);
			var pageTypeItems = GetPageTypeSelectList(pageTypeId, includeAll: true);
			ViewBag.StatusList = new SelectList(statusItems, "Value", "Text", status);
			ViewBag.PageTypeList = new SelectList(pageTypeItems, "Value", "Text", pageTypeId);
			ViewBag.PageSizeList = new SelectList(new[] { 5, 10, 20, 50, 100 }, pageSize);

			// 目前的篩選條件（查詢框、篩選標籤、分頁連結都要帶著）
			ViewBag.Keyword = keyword;
			ViewBag.Status = status;
			ViewBag.PageTypeId = pageTypeId;
			ViewBag.StatusName = string.IsNullOrWhiteSpace(status)
				? null
				: statusItems.FirstOrDefault(i => i.Value == status)?.Text;
			ViewBag.PageTypeName = pageTypeId is > 0
				? pageTypeItems.FirstOrDefault(i => i.Value == pageTypeId.Value.ToString())?.Text
				: null;
			ViewBag.SortField = sortField;
			ViewBag.SortOrder = sortOrder;

			var paged = pages.ToPagedList(pageNumber, pageSize);

			// 頁碼超出範圍（例如刪掉最後一頁的最後一筆）→ 改到最後一頁
			if (paged.PageCount > 0 && pageNumber > paged.PageCount)
				return Redirect(ListQuery.Page(HttpContext, paged.PageCount));

			ListReturnUrl.Remember(HttpContext, "Pages");
			return View(paged);
		}
		// ======================================
		// 新增 (Create) GET
		// ======================================
		public IActionResult Create()
		{
			var vm = new PageEditVM
			{
				Status = PageStatus.Draft,
				StatusList = GetStatusSelectList(PageStatus.Draft),
				TagOptions = new MultiSelectList(
					_db.CntTags.Where(t => t.IsActive).ToList(),
					"TagId", "TagName"
				),
				Blocks = new List<CntPageBlock>(),
				HasSchedule = false
			};

			PreparePageEditVM(vm);
			return View(vm);
		}

		// ======================================
		// 新增 (Create) POST
		// ======================================
		[HttpPost]
		[ValidateAntiForgeryToken]
		public IActionResult Create(PageEditVM model)
		{
			if (model.IsHomePage)
			{
				ModelState.Remove(nameof(model.SelectedTagIds));
			}
			ValidatePageModel(model, null);

			// 驗證排程
			if (model.HasSchedule)
			{
				if (!model.ActionType.HasValue)
					ModelState.AddModelError(nameof(model.ActionType), "請選擇排程動作");

				if (!model.ScheduledDate.HasValue)
					ModelState.AddModelError(nameof(model.ScheduledDate), "請輸入排程時間");
			}

			if (!ModelState.IsValid)
			{
				PreparePageEditVM(model);
				return View(model);
			}

			using var tx = _db.Database.BeginTransaction();
			try
			{
				var pageEntity = new CntPage
				{
					Title = model.Title,
					Status = ((int)model.Status).ToString(),
					PageTypeId = model.PageTypeId,
					CreatedDate = DateTime.Now,
					RevisedDate = null
				};

				// ✅ 發佈日期處理
				HandlePublishedDate(pageEntity, model);

				_db.CntPages.Add(pageEntity);
				_db.SaveChanges();

				// 處理排程 (Schedule)
				if (model.HasSchedule && model.ActionType.HasValue && model.ScheduledDate.HasValue)
				{
					var scheduleService = new ScheduleService(_db);
					if (!scheduleService.TryUpsert(new PageEditVM
					{
						PageId = pageEntity.PageId,
						ActionType = model.ActionType,
						ScheduledDate = model.ScheduledDate
					}, out var error))
					{
						throw new UserFacingException(error);
					}
				}
				else
				{
					new ScheduleService(_db).ClearAll(pageEntity.PageId);
				}

				// 處理 Tags
				if (model.SelectedTagIds?.Any() == true)
				{
					foreach (var tagId in model.SelectedTagIds)
					{
						_db.CntPageTags.Add(new CntPageTag
						{
							PageId = pageEntity.PageId,
							TagId = tagId,
							CreatedDate = DateTime.Now
						});
					}
				}

				_db.SaveChanges();
				tx.Commit();

				TempData["Msg"] = "文章已建立";

				// 新文章排在最前面 → 回列表第一頁並標示這一筆
				return Redirect(ListReturnUrl.Build(HttpContext, Url, "Pages", pageEntity.PageId, firstPage: true));
			}
			catch (UserFacingException ex)
			{
				tx.Rollback();
				ModelState.AddModelError("", $"建立失敗：{ex.Message}");
				PreparePageEditVM(model);
				return View(model);
			}
			catch (Exception ex)
			{
				tx.Rollback();
				_logger.LogError(ex, "CNT 文章建立失敗");
				ModelState.AddModelError("", "建立失敗，請稍後再試");
				PreparePageEditVM(model);
				return View(model);
			}
		}

		// ======================================
		// 編輯 (Edit) GET
		// ======================================
		public IActionResult Edit(int id)
		{
			var page = _db.CntPages
				.Include(p => p.CntPageBlocks)
				.FirstOrDefault(p => p.PageId == id && p.Status != "9");

			if (page == null) return NotFound();

			var selectedTagIds = _db.CntPageTags
				.Where(pt => pt.PageId == id)
				.Select(pt => pt.TagId)
				.ToList();

			var vm = new PageEditVM
			{
				PageId = page.PageId,
				Title = page.Title,
				Status = (PageStatus)int.Parse(page.Status),
				RevisedDate = page.RevisedDate,
				StatusList = GetStatusSelectList((PageStatus)int.Parse(page.Status)),
				SelectedTagIds = selectedTagIds,
				TagOptions = new MultiSelectList(
					_db.CntTags.Where(t => t.IsActive),
					"TagId", "TagName", selectedTagIds
				),
				Blocks = page.CntPageBlocks.OrderBy(b => b.OrderSeq).ToList(),
				PageTypeId = page.PageTypeId
			};

			var existingSchedule = _db.CntSchedules
				.Where(s => s.PageId == id)
				.OrderByDescending(s => s.ScheduledDate)
				.FirstOrDefault();

			if (existingSchedule != null)
			{
				vm.HasSchedule = true;
				vm.ActionType = int.TryParse(existingSchedule.ActionType, out var atInt)
					? (ActionType)atInt
					: null;
				vm.ScheduledDate = existingSchedule.ScheduledDate;
			}
			else
			{
				vm.HasSchedule = false;
			}

			PreparePageEditVM(vm);
			return View(vm);
		}

		// ======================================
		// 編輯 (Edit) POST
		// ======================================
		[HttpPost]
		[ValidateAntiForgeryToken]
		public IActionResult Edit(PageEditVM model)
		{
			if (model.IsHomePage)
			{
				ModelState.Remove(nameof(model.SelectedTagIds));
			}

			// 回收桶裡的文章不能編輯（要先還原）
			var existing = _db.CntPages.AsNoTracking()
				.FirstOrDefault(p => p.PageId == model.PageId && p.Status != DeletedStatus);
			if (existing == null) return NotFound();
			ValidatePageModel(model, existing);

			if (model.HasSchedule)
			{
				if (!model.ActionType.HasValue)
					ModelState.AddModelError(nameof(model.ActionType), "請選擇排程動作");

				if (!model.ScheduledDate.HasValue)
					ModelState.AddModelError(nameof(model.ScheduledDate), "請輸入排程時間");
			}

			if (!ModelState.IsValid)
			{
				PreparePageEditVM(model);
				return View(model);
			}

			using var tx = _db.Database.BeginTransaction();
			try
			{
				var pageEntity = _db.CntPages.FirstOrDefault(p => p.PageId == model.PageId && p.Status != DeletedStatus);
				if (pageEntity == null) return NotFound();

				pageEntity.Title = model.Title;
				pageEntity.Status = ((int)model.Status).ToString();
				pageEntity.PageTypeId = model.PageTypeId; // 已檢查：分類存在，且不會在首頁與一般文章之間轉換
				pageEntity.RevisedDate = DateTime.Now;

				// ✅ 處理 PublishedDate
				HandlePublishedDate(pageEntity, model);

				// 更新排程
				if (model.HasSchedule && model.ActionType.HasValue && model.ScheduledDate.HasValue)
				{
					var scheduleService = new ScheduleService(_db);
					if (!scheduleService.TryUpsert(model, out var error))
						throw new UserFacingException(error);
				}
				else
				{
					new ScheduleService(_db).ClearAll(pageEntity.PageId);
				}

				// 更新 Tags
				var oldTags = _db.CntPageTags.Where(pt => pt.PageId == pageEntity.PageId);
				_db.CntPageTags.RemoveRange(oldTags);

				if (model.SelectedTagIds?.Any() == true)
				{
					foreach (var tagId in model.SelectedTagIds)
					{
						_db.CntPageTags.Add(new CntPageTag
						{
							PageId = pageEntity.PageId,
							TagId = tagId,
							CreatedDate = DateTime.Now
						});
					}
				}

				_db.SaveChanges();
				tx.Commit();

				TempData["Msg"] = "文章修改成功";

				// 回到點進來的那一頁，並標示剛剛編輯的文章
				return Redirect(ListReturnUrl.Build(HttpContext, Url, "Pages", model.PageId));
			}
			catch (UserFacingException ex)
			{
				tx.Rollback();
				ModelState.AddModelError("", $"修改失敗：{ex.Message}");
				PreparePageEditVM(model);
				return View(model);
			}
			catch (Exception ex)
			{
				tx.Rollback();
				_logger.LogError(ex, "CNT 文章修改失敗 PageId={PageId}", model.PageId);
				ModelState.AddModelError("", "修改失敗，請稍後再試");
				PreparePageEditVM(model);
				return View(model);
			}
		}

		// ======================================
		// 重建下拉選單 & 區塊
		// ======================================
		private void PreparePageEditVM(PageEditVM model)
		{
			model.StatusList = GetStatusSelectList(model.Status);

			model.TagOptions = new MultiSelectList(
				_db.CntTags.Where(t => t.IsActive).ToList(),
				"TagId", "TagName", model.SelectedTagIds
			);

			model.Blocks ??= _db.CntPageBlocks
				.Where(b => b.PageId == model.PageId)
				.OrderBy(b => b.OrderSeq).ToList();

			ViewBag.PageTypeList = new SelectList(
										GetPageTypeSelectList(model.PageTypeId),
										"Value",
										"Text",
										model.PageTypeId
									);


			ViewBag.ActionTypeList = new SelectList(
				Enum.GetValues(typeof(ActionType))
					.Cast<ActionType>()
					.Select(a => new { Value = (int)a, Text = a.ToDisplayName() }),
				"Value", "Text", model.ActionType
			);
		}

		// ======================================
		// 詳細頁 Details
		// ======================================
		public IActionResult Details(int id)
		{
			var pageEntity = _db.CntPages
				.Include(p => p.CntPageBlocks)
				.FirstOrDefault(p => p.PageId == id && p.Status != "9");

			if (pageEntity == null) return NotFound();

			var tagNames = (from pt in _db.CntPageTags
							join t in _db.CntTags on pt.TagId equals t.TagId
							where pt.PageId == id
							select t.TagName).ToList();

			var schedules = _db.CntSchedules
				.Where(s => s.PageId == id)
				.OrderBy(s => s.ScheduledDate)
				.Select(s => new ScheduleVM
				{
					ScheduleId = s.ScheduleId,
					ScheduledDate = s.ScheduledDate,
					ActionTypeRaw = s.ActionType,
					StatusRaw = s.Status
				})
				.ToList();

			var vm = new PageDetailVM
			{
				PageId = pageEntity.PageId,
				Title = pageEntity.Title,
				Status = (PageStatus)int.Parse(pageEntity.Status),
				CreatedDate = pageEntity.CreatedDate,
				RevisedDate = pageEntity.RevisedDate,
				PageTypeId = pageEntity.PageTypeId,
				PageTypeName = _db.CntPageTypes
					 .Where(pt => pt.PageTypeId == pageEntity.PageTypeId)
					 .Select(pt => pt.TypeName)
					 .FirstOrDefault() ?? "未知類別",
				TagNames = tagNames,
				Blocks = pageEntity.CntPageBlocks.OrderBy(b => b.OrderSeq).ToList(),
				Schedules = schedules
			};

			return View(vm);
		}

		// ======================================
		// 軟刪除 (Delete)
		// ======================================
		public IActionResult Delete(int id)
		{
			var page = _db.CntPages
				.Where(p => p.PageId == id)
				.Select(p => new
				{
					p.PageId,
					p.Title,
					p.Status,
					p.RevisedDate,
					p.PageTypeId,
					PageTypeName = p.PageType.TypeName
				})
				.FirstOrDefault();

			if (page == null) return NotFound();

			if (page.PageTypeId == HomePageTypeId)
				return BadRequest("首頁不能刪除");

			var vm = new PageEditVM
			{
				PageId = page.PageId,
				Title = page.Title,
				Status = (PageStatus)int.Parse(page.Status),
				RevisedDate = page.RevisedDate,
				PageTypeId = page.PageTypeId,
				PageTypeName = page.PageTypeName ?? "未分類"
			};

			return View(vm);
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public IActionResult Delete(PageEditVM model)
		{
			var pageEntity = _db.CntPages.Find(model.PageId);
			if (pageEntity == null) return NotFound();

			if (pageEntity.PageTypeId == HomePageTypeId)
				return BadRequest("首頁不能刪除");

			pageEntity.Status = ((int)PageStatus.Deleted).ToString();
			pageEntity.RevisedDate = DateTime.Now;

			new ScheduleService(_db).ClearAll(pageEntity.PageId);
			_db.SaveChanges();

			TempData["Msg"] = "文章已移到回收桶";

			// 回到原本那一頁（若那頁已空，Index 會自動改到最後一頁）
			return Redirect(ListReturnUrl.Build(HttpContext, Url, "Pages"));
		}

		// ======================================
		// 回收桶 (RecycleBin)
		// ======================================
		public IActionResult RecycleBin(
			int? page,
			string? keyword,
			int pageSize = 10,
			string? status = null,
			int? pageTypeId = null,
			string sortField = "DeletedDate",
			string sortOrder = "desc")
		{
			int pageNumber = Math.Clamp(page ?? 1, 1, MaxPageNumber);
			pageSize = pageSize is > 0 and <= MaxPageSize ? pageSize : 10;

			var query = _db.CntPages
				.Where(p => p.Status == ((int)PageStatus.Deleted).ToString());

			if (!string.IsNullOrWhiteSpace(keyword))
			{
				keyword = keyword.Trim();
				if (keyword.Length > MaxKeywordLength) keyword = keyword[..MaxKeywordLength];
				if (int.TryParse(keyword, out int idValue))
					query = query.Where(p => p.PageId == idValue || p.Title.Contains(keyword));
				else
					query = query.Where(p => p.Title.Contains(keyword));
			}

			if (pageTypeId.HasValue && pageTypeId > 0)
				query = query.Where(p => p.PageTypeId == pageTypeId.Value);

			// ↕ 排序（刪除時間 = 最後修改時間，沒有就用建立時間）
			var asc = sortOrder == "asc";
			IOrderedQueryable<CntPage> ordered = sortField switch
			{
				"PageId" => asc ? query.OrderBy(p => p.PageId) : query.OrderByDescending(p => p.PageId),
				"Title" => asc ? query.OrderBy(p => p.Title) : query.OrderByDescending(p => p.Title),
				"PageType" => asc ? query.OrderBy(p => p.PageType.TypeName) : query.OrderByDescending(p => p.PageType.TypeName),
				_ => asc ? query.OrderBy(p => p.RevisedDate ?? p.CreatedDate) : query.OrderByDescending(p => p.RevisedDate ?? p.CreatedDate)
			};

			var deletedPages = ordered
				.ThenByDescending(p => p.PageId)
				.Select(p => new PageListVM
				{
					PageId = p.PageId,
					Title = p.Title,
					Status = (PageStatus)int.Parse(p.Status),
					CreatedDate = p.CreatedDate,
					RevisedDate = p.RevisedDate,
					PageTypeName = p.PageType.TypeName
				});

			ViewBag.Keyword = keyword;
			ViewBag.Status = status;
			ViewBag.PageTypeId = pageTypeId;
			ViewBag.SortField = sortField;
			ViewBag.SortOrder = sortOrder;
			ViewBag.PageSizeList = new SelectList(new[] { 5, 10, 20, 50, 100 }, pageSize);

			var pageTypeOptions = _db.CntPageTypes
				.Select(pt => new { pt.PageTypeId, pt.TypeName })
				.ToList();

			pageTypeOptions.Insert(0, new { PageTypeId = 0, TypeName = "全部分類" });

			ViewBag.PageTypeList = new SelectList(pageTypeOptions, "PageTypeId", "TypeName", pageTypeId ?? 0);

			ViewBag.StatusList = new SelectList(new[]
			{
				new { Value = "", Text = "全部" },
				new { Value = "deleted", Text = "已刪除" }
			}, "Value", "Text", status);

			var paged = deletedPages.ToPagedList(pageNumber, pageSize);

			// 頁碼超出範圍（例如還原或刪除了最後一頁的最後一筆）→ 改到最後一頁
			if (paged.PageCount > 0 && pageNumber > paged.PageCount)
				return Redirect(ListQuery.Page(HttpContext, paged.PageCount));

			return View(paged);
		}

		/// <summary>
		/// 還原、永久刪除後回到回收桶。表單網址帶著回收桶當時的查詢字串
		/// （頁碼、每頁筆數、篩選、排序），原樣帶回。
		/// </summary>
		private IActionResult BackToRecycleBin()
			=> Redirect(Url.Action(nameof(RecycleBin)) + Request.QueryString);

		// ======================================
		// 復原 (Restore)
		// ======================================
		[HttpPost]
		[ValidateAntiForgeryToken]
		public IActionResult Restore(int id)
		{
			var pageEntity = _db.CntPages.Find(id);
			if (pageEntity == null) return NotFound();

			// 只有回收桶裡的文章能還原（直接送出請求會把已發佈的文章改回草稿）
			if (pageEntity.Status != DeletedStatus)
			{
				TempData["Error"] = "這篇文章不在回收桶裡";
				return BackToRecycleBin();
			}

			pageEntity.Status = ((int)PageStatus.Draft).ToString();
			pageEntity.RevisedDate = DateTime.Now;
			pageEntity.PublishedDate = null; // ✅ 草稿 → 清空日期

			_db.SaveChanges();
			TempData["Msg"] = "文章已復原";

			return BackToRecycleBin();
		}

		// ======================================
		// 永久刪除 (Destroy)
		// ======================================
		[HttpPost]
		[ValidateAntiForgeryToken]
		public IActionResult Destroy(int id)
		{
			if (!_pageDeletionService.PermanentlyDeletePage(id, out var error))
				TempData["Error"] = error;

			return BackToRecycleBin();
		}
	}
}

