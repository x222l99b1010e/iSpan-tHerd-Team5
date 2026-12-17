using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Infra.Models;
using tHerdBackend.SUP.Rcl.Areas.SUP.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SUP.Data.Helpers;

namespace tHerdBackend.SUP.Rcl.Areas.SUP.Controllers
{
	[Area("SUP")]
	public class SuppliersController : Controller
	{
		private readonly tHerdDBContext _context;
		private readonly ICurrentUser _me;
		private readonly UserManager<ApplicationUser> _userMgr;
		private readonly ILogger<SuppliersController> _logger;

		private const int MaxPageSize = 100;

		public SuppliersController(
			tHerdDBContext context, 
			ICurrentUser me,
			UserManager<ApplicationUser> userMgr,
			ILogger<SuppliersController> logger)
		{
			_context = context;
			_me = me;
			_userMgr = userMgr;
			_logger = logger;
		}

		// GET: SUP/Suppliers/Index
		[HttpGet]
		public IActionResult Index()
		{
			return View();
		}

		// POST: SUP/Suppliers/IndexJson
		[HttpPost]
		public async Task<IActionResult> IndexJson()
		{
			// 從 DataTables POST 取得參數
			int.TryParse(Request.Form["draw"].FirstOrDefault(), out var drawNo);
			var draw = drawNo.ToString();
			int.TryParse(Request.Form["start"].FirstOrDefault(), out var start);
			start = Math.Max(start, 0);
			if (!int.TryParse(Request.Form["length"].FirstOrDefault(), out var length) || length <= 0) length = 10;
			length = Math.Min(length, MaxPageSize); // 每頁最多 MaxPageSize 筆
			var searchValue = (Request.Form["search[value]"].FirstOrDefault() ?? "").Trim();
			if (searchValue.Length > 100) searchValue = searchValue[..100];

			// 取得排序資訊
			int.TryParse(Request.Form["order[0][column]"].FirstOrDefault(), out var sortColumnIndex);
			var sortDirection = Request.Form["order[0][dir]"].FirstOrDefault() == "desc" ? "desc" : "asc";

			// 建立查詢
			var query = _context.SupSuppliers.AsQueryable();

			// 搜尋功能
			if (!string.IsNullOrEmpty(searchValue))
			{
				query = query.Where(s =>
					EF.Functions.Like(s.SupplierName, $"%{searchValue}%") ||
					EF.Functions.Like(s.ContactName, $"%{searchValue}%") ||
					EF.Functions.Like(s.Phone, $"%{searchValue}%") ||
					EF.Functions.Like(s.Email, $"%{searchValue}%")
				);
			}

			// 計算總筆數與過濾後筆數
			var totalRecords = await _context.SupSuppliers.CountAsync();
			var filteredRecords = await query.CountAsync();

			// 排序
			query = sortColumnIndex switch
			{
				0 => sortDirection == "asc"
						? query.OrderBy(s => s.RevisedDate ?? s.CreatedDate)
						: query.OrderByDescending(s => s.RevisedDate ?? s.CreatedDate),
				1 => sortDirection == "asc" ? query.OrderBy(s => s.SupplierName) : query.OrderByDescending(s => s.SupplierName),
				2 => sortDirection == "asc" ? query.OrderBy(s => s.ContactName) : query.OrderByDescending(s => s.ContactName),
				3 => sortDirection == "asc" ? query.OrderBy(s => s.Phone) : query.OrderByDescending(s => s.Phone),
				4 => sortDirection == "asc" ? query.OrderBy(s => s.Email) : query.OrderByDescending(s => s.Email),
				5 => sortDirection == "asc" ? query.OrderBy(s => s.IsActive) : query.OrderByDescending(s => s.IsActive),
				_ => query.OrderByDescending(s => s.RevisedDate ?? s.CreatedDate),
			};

			// 分頁與選取欄位
			var data = await query
				.Skip(start)
				.Take(length)
				.Select(s => new
				{
					supplierId = s.SupplierId,
					supplierName = s.SupplierName,
					contactName = s.ContactName,
					phone = s.Phone,
					email = s.Email,
					isActive = s.IsActive,
		            sortDate = s.RevisedDate ?? s.CreatedDate  // 前端序號排序用
				}).ToListAsync();

			// 回傳給 DataTables
			return Ok(new
			{
				draw,
				recordsTotal = totalRecords,
				recordsFiltered = filteredRecords,
				data
			});
		}

		// GET: SUP/Suppliers/Create
		[HttpGet]
		public IActionResult Create()
		{
			// 空物件給 Partial View 使用
			var viewModel = new SupplierContactViewModel();

			ViewBag.FormAction = "Create"; // 告訴 Partial View 這是 Create 動作
			//return PartialView("Partials/_SupplierFormPartial", viewModel); // 回傳 Partial View
			return PartialView("~/Areas/SUP/Views/Suppliers/Partials/_SupplierFormPartial.cshtml", viewModel);
		}

		// POST: SUP/Suppliers/Create
		// To protect from overposting attacks, enable the specific properties you want to bind to.
		// For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Create([Bind("SupplierName,ContactName,Phone,Email,IsActive")] SupplierContactViewModel supplierVm)
		{

			var userId = _me.Id; // Claims 裡的 Id
			var user = await _userMgr.Users
				.AsNoTracking()
				.FirstOrDefaultAsync(u => u.Id == userId);

			if (user == null)
				return Json(new { success = false, message = "找不到使用者資料" });

			int currentUserId = user.UserNumberId;

			if (ModelState.IsValid)
			{
				var supEntity = new SupSupplier
				{
					SupplierName = supplierVm.SupplierName,
					ContactName = supplierVm.ContactName,
					Phone = supplierVm.Phone,
					Email = supplierVm.Email,
					IsActive = supplierVm.IsActive,

					Creator = currentUserId,
					CreatedDate = DateTime.Now,
				};

				_context.SupSuppliers.Add(supEntity);
				await _context.SaveChangesAsync();

        // 回傳前端需要的完整資料
        return Json(new
        {
            success = true,
            isCreate = true,
            supplier = new
            {
                supplierId = supEntity.SupplierId,
                supplierName = supEntity.SupplierName,
                contactName = supEntity.ContactName,
                phone = supEntity.Phone,
                email = supEntity.Email,
                isActive = supEntity.IsActive
            }
        });			}

			// 驗證失敗回 Partial
			//return PartialView("Partials/_SupplierFormPartial", supplierVm);
			return PartialView("~/Areas/SUP/Views/Suppliers/Partials/_SupplierFormPartial.cshtml", supplierVm);

		}

		// GET: SUP/Suppliers/Edit/5
		[HttpGet]
		public async Task<IActionResult> Edit(int? id)
		{
			if (id == null) { return NotFound(); }

			var supEntity = await _context.SupSuppliers.FindAsync(id);
			if (supEntity == null) { return NotFound(); }


			//  帶入 SupSupplier 的值，Partial View 顯示原本的資料
			var viewModel = new SupplierContactViewModel
			{
				SupplierId = supEntity.SupplierId,
				SupplierName = supEntity.SupplierName,
				ContactName = supEntity.ContactName,
				Phone = supEntity.Phone,
				Email = supEntity.Email,
				IsActive = supEntity.IsActive
			};

			ViewBag.FormAction = "Edit"; // 告訴 Partial View 這是 Edit 動作
			//return PartialView("Partials/_SupplierFormPartial", viewModel); // 回傳 Partial View
			return PartialView("~/Areas/SUP/Views/Suppliers/Partials/_SupplierFormPartial.cshtml", viewModel);

		}

		// POST: SUP/Suppliers/Edit/5
		// To protect from overposting attacks, enable the specific properties you want to bind to.
		// For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Edit(int id, SupplierContactViewModel model)
		{
			if (id != model.SupplierId) return NotFound();

			if (ModelState.IsValid)
			{
				try
				{
					var supEntity = await _context.SupSuppliers.FindAsync(id);
					if (supEntity == null)
						return Json(new { success = false, message = "找不到資料" });

					// 檢查是否未變更
					if (EntityComparer.IsUnchanged(
							supEntity, model,
							nameof(SupSupplier.SupplierName),
							nameof(SupSupplier.ContactName),
							nameof(SupSupplier.Phone),
							nameof(SupSupplier.Email),
							nameof(SupSupplier.IsActive)))
					{
						return Json(new { success = false, message = "未變更" });
					}

					var userId = _me.Id; // Claims 裡的 Id
					var user = await _userMgr.Users
						.AsNoTracking()
						.FirstOrDefaultAsync(u => u.Id == userId);

					if (user == null)
						return Json(new { success = false, message = "找不到使用者資料" });

					int currentUserId = user.UserNumberId;

					// 有變更 → 更新欄位
					supEntity.SupplierName = model.SupplierName;
					supEntity.ContactName = model.ContactName;
					supEntity.Phone = model.Phone;
					supEntity.Email = model.Email;
					supEntity.IsActive = model.IsActive;

					supEntity.Reviser = currentUserId;
					supEntity.RevisedDate = DateTime.Now;

					_context.Update(supEntity);
					await _context.SaveChangesAsync();

					return Json(new
					{
						success = true,
						isCreate = false,
						supplier = new
						{
							supplierId = supEntity.SupplierId,
							supplierName = supEntity.SupplierName,
							contactName = supEntity.ContactName,
							phone = supEntity.Phone,
							email = supEntity.Email,
							isActive = supEntity.IsActive
						}
					});

				}
				catch (DbUpdateConcurrencyException)
				{
					return Json(new { success = false, message = "資料已被其他使用者修改" });
				}
				catch (Exception ex)
				{
					_logger.LogError(ex, "修改供應商失敗 SupplierId={SupplierId}", id);
					return Json(new { success = false, message = "修改供應商失敗，請稍後再試" });
				}
			}

			// 驗證失敗 → 回傳 PartialView
			//return PartialView("Partials/_SupplierFormPartial", model);
			return PartialView("~/Areas/SUP/Views/Suppliers/Partials/_SupplierFormPartial.cshtml", model);

		}

		// 切換啟用狀態 Action 
		// POST: SUP/Suppliers/ToggleActive/5
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ToggleActive(int id, bool isActive)
		{
			try
			{
				var supEntity = await _context.SupSuppliers.FindAsync(id);
				if (supEntity == null)
					return Json(new { success = false, message = "找不到該供應商" });

				var userId = _me.Id; // Claims 裡的 Id
				var user = await _userMgr.Users
					.AsNoTracking()
					.FirstOrDefaultAsync(u => u.Id == userId);

				if (user == null)
					return Json(new { success = false, message = "找不到使用者資料" });

				int currentUserId = user.UserNumberId;

				supEntity.IsActive = isActive;
				supEntity.Reviser = currentUserId; // 取登入ID
				supEntity.RevisedDate = DateTime.Now;

				await _context.SaveChangesAsync();
				return Json(new { success = true, newStatus = isActive });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "切換供應商狀態失敗 SupplierId={SupplierId}", id);
				return Json(new { success = false, message = "切換狀態失敗，請稍後再試" });
			}
		}


		//GET: SUP/Suppliers/Details/5
		[HttpGet]
		public async Task<IActionResult> Details(int? id)
		{
			if (id == null) { return NotFound(); }

			var supEntity = await _context.SupSuppliers
				.Include(s => s.SupBrands) // 對應到 SupSupplier 裡的 ICollection<SupBrand>
				.FirstOrDefaultAsync(s => s.SupplierId == id);

			if (supEntity == null) { return NotFound(); }

			//  帶入 SupSupplier 的值，Partial View 顯示原本的資料
			var model = new SupplierContactViewModel
			{
				SupplierId = supEntity.SupplierId,
				SupplierName = supEntity.SupplierName,
				ContactName = supEntity.ContactName,
				Phone = supEntity.Phone,
				Email = supEntity.Email,
				IsActive = supEntity.IsActive,

				BrandNames = supEntity.SupBrands.Select(b => b.BrandName).ToList(),

				Creator = supEntity.Creator,
				CreatedDate = supEntity.CreatedDate,
				Reviser = supEntity.Reviser,
				RevisedDate = supEntity.RevisedDate
			};

			//return PartialView("Partials/_SupplierInfoPartial", model); // 回傳 Partial View
			return PartialView("~/Areas/SUP/Views/Suppliers/Partials/_SupplierInfoPartial.cshtml", model);
		}

		// POST: SUP/Suppliers/DeleteAjax/5
		// 還有品牌掛在這個供應商底下時不刪，請改用停用
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> DeleteAjax(int id)
		{
			try
			{
				var supEntity = await _context.SupSuppliers.FindAsync(id);
				if (supEntity == null)
					return Json(new { success = false, message = "找不到該供應商" });

				if (await _context.SupBrands.AnyAsync(b => b.SupplierId == id))
					return Json(new { success = false, message = "這個供應商還有品牌，不能刪除，請改用停用" });

				_context.SupSuppliers.Remove(supEntity);
				await _context.SaveChangesAsync();
				return Json(new { success = true });
			}
			catch (DbUpdateException ex)
			{
				_logger.LogWarning(ex, "刪除供應商失敗（仍被參照）SupplierId={SupplierId}", id);
				return Json(new { success = false, message = "這個供應商仍被其他資料使用，不能刪除，請改用停用" });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "刪除供應商失敗 SupplierId={SupplierId}", id);
				return Json(new { success = false, message = "刪除失敗，請稍後再試" });
			}
		}


		private bool SupSupplierExists(int id)
		{
			return _context.SupSuppliers.Any(e => e.SupplierId == id);
		}
	}
}
