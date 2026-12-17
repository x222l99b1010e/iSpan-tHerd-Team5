using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.SUP;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Infra.Models;
using tHerdBackend.SUP.Rcl.Areas.SUP.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.SUP.Logistics;

namespace tHerdBackend.SUP.Rcl.Areas.SUP.Controllers
{
	[Area("SUP")]
	public class LogisticsController : Controller
	{
		private readonly tHerdDBContext _context;
		private readonly ICurrentUser _me;
		private readonly UserManager<ApplicationUser> _userMgr;
		private readonly ILogger<LogisticsController> _logger;

		private const int MaxPageSize = 100;
		private const decimal MaxWeight = 99999m;
		private const decimal MaxFee = 99999m;

		public LogisticsController(
			tHerdDBContext context,
			ICurrentUser me,
			UserManager<ApplicationUser> userMgr,
			ILogger<LogisticsController> logger)
		{
			_context = context;
			_me = me;
			_userMgr = userMgr;
			_logger = logger;
		}

		// 目前登入者的人員編號；找不到時回 null（呼叫端拒絕操作）
		private async Task<int?> GetCurrentUserNumberIdAsync()
		{
			var userId = _me.Id;
			if (string.IsNullOrEmpty(userId)) return null;
			var user = await _userMgr.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
			return user?.UserNumberId;
		}

		#region index
		// GET: /SUP/Logistics/Index
		[HttpGet]
		public IActionResult Index()
		{
			return View();
		}

		// POST: SUP/Logistics/IndexJson
		[HttpPost("SUP/Logistics/IndexJson")]
		public async Task<IActionResult> IndexJson()
		{
			// 取得 DataTables POST 參數
			int.TryParse(Request.Form["draw"].FirstOrDefault(), out var drawNo);
			var draw = drawNo.ToString();
			int.TryParse(Request.Form["start"].FirstOrDefault(), out var start);
			start = Math.Max(start, 0);
			if (!int.TryParse(Request.Form["length"].FirstOrDefault(), out var length) || length <= 0) length = 10;
			length = Math.Min(length, MaxPageSize); // 每頁最多 MaxPageSize 筆
			var searchValue = (Request.Form["search[value]"].FirstOrDefault() ?? "").Trim();
			if (searchValue.Length > 100) searchValue = searchValue[..100];

			// 排序資訊
			int.TryParse(Request.Form["order[0][column]"].FirstOrDefault(), out var sortColumnIndex);
			var sortDirection = Request.Form["order[0][dir]"].FirstOrDefault() == "desc" ? "desc" : "asc";

			// 建立查詢
			var query = _context.SupLogistics.AsQueryable();

			// 搜尋功能（物流商名稱 / 配送方式）
			if (!string.IsNullOrEmpty(searchValue))
			{
				query = query.Where(l =>
					EF.Functions.Like(l.LogisticsName, $"%{searchValue}%") ||
					EF.Functions.Like(l.ShippingMethod, $"%{searchValue}%")
				);
			}

			// 總筆數與過濾後筆數
			var totalRecords = await _context.SupLogistics.CountAsync();
			var filteredRecords = await query.CountAsync();

			// 排序
			query = sortColumnIndex switch
			{
				0 => sortDirection == "asc"
						? query.OrderBy(l => l.RevisedDate ?? l.CreatedDate)
						: query.OrderByDescending(l => l.RevisedDate ?? l.CreatedDate),
				1 => sortDirection == "asc" ? query.OrderBy(l => l.LogisticsId) : query.OrderByDescending(l => l.LogisticsId),
				2 => sortDirection == "asc" ? query.OrderBy(l => l.LogisticsName) : query.OrderByDescending(l => l.LogisticsName),
				3 => sortDirection == "asc" ? query.OrderBy(l => l.ShippingMethod) : query.OrderByDescending(l => l.ShippingMethod),
				4 => sortDirection == "asc" ? query.OrderBy(l => l.IsActive) : query.OrderByDescending(l => l.IsActive),
				_ => query.OrderByDescending(l => l.RevisedDate ?? l.CreatedDate)
			};

			// 分頁與選取欄位
			var data = await query
				.Skip(start)
				.Take(length)
				.Select(l => new
				{
					logisticsId = l.LogisticsId,
					logisticsName = l.LogisticsName,
					shippingMethod = l.ShippingMethod,
					isActive = l.IsActive,
					sortDate = l.RevisedDate ?? l.CreatedDate
				})
				.ToListAsync();

			// 回傳給 DataTables
			return Json(new
			{
				draw,
				recordsTotal = totalRecords,
				recordsFiltered = filteredRecords,
				data
			});
		}

		#endregion

		#region 子表、Rate
		// 子表展開
		// GET: /SUP/Logistics/GetByLogisticsId
		[HttpGet]
		public async Task<IActionResult> GetByLogisticsId(int id)
		{
			try
			{
				var rates = await _context.SupLogisticsRates
					.Where(r => r.LogisticsId == id)
					.OrderBy(r => r.WeightMin)
					.Select(r => new LogisticsRateDto
					{
						LogisticsRateId = r.LogisticsRateId,
						LogisticsId = r.LogisticsId,
						WeightMin = r.WeightMin,
						WeightMax = r.WeightMax,
						ShippingFee = r.ShippingFee,
						IsActive = r.IsActive
					})
					.ToListAsync();

				return Json(rates);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "查詢運費區間失敗 LogisticsId={LogisticsId}", id);
				return StatusCode(500, new { message = "查詢運費區間失敗，請稍後再試" });
			}
		}


		// 運費區間規則（和結帳算運費一致）：
		// 每段涵蓋「上一段上限（不含）～本段上限（含）」，前後段共用邊界；上限 NULL 表示無限大。
		// 結帳時取「上限 >= 總重」中上限最小的一段，所以區間之間即使有空隙也會歸到下一段。

		// 把 [min, max] 放進現有區間：被完全蓋住的刪除、部分重疊的截斷、新區間落在舊區間中間時把舊區間切成兩段
		private void ApplyRange(List<SupLogisticsRate> rates, decimal min, decimal? max, int reviserId, int? excludeId = null)
		{
			var newMax = max ?? decimal.MaxValue;
			foreach (var rate in rates.ToList())
			{
				if (rate.LogisticsRateId == excludeId && excludeId.HasValue)
					continue;

				var rMin = rate.WeightMin;
				var rMax = rate.WeightMax ?? decimal.MaxValue;
				if (!(rMax > min && rMin < newMax))
					continue; // 沒有重疊

				if (min <= rMin && newMax >= rMax)
				{
					_context.SupLogisticsRates.Remove(rate); // 完全被蓋住
					rates.Remove(rate);
					continue;
				}

				if (min <= rMin)
				{
					rate.WeightMin = newMax; // 新區間蓋住舊區間前半段
				}
				else if (newMax >= rMax)
				{
					rate.WeightMax = min;    // 新區間蓋住舊區間後半段
				}
				else
				{
					// 新區間在舊區間中間：舊區間切成前後兩段，後段沿用原本運費
					var upper = new SupLogisticsRate
					{
						LogisticsId = rate.LogisticsId,
						WeightMin = newMax,
						WeightMax = rate.WeightMax,
						ShippingFee = rate.ShippingFee,
						IsActive = rate.IsActive,
						Reviser = reviserId,
						RevisedDate = DateTime.Now
					};
					_context.SupLogisticsRates.Add(upper);
					rate.WeightMax = min;
				}
				rate.Reviser = reviserId;
				rate.RevisedDate = DateTime.Now;
			}
		}

		private static string? ValidateRange(decimal weightMin, decimal? weightMax, decimal shippingFee)
		{
			if (weightMin < 0 || weightMin > MaxWeight)
				return $"最小重量必須介於 0～{MaxWeight}";
			if (weightMax.HasValue && (weightMax.Value <= weightMin || weightMax.Value > MaxWeight))
				return "最大重量必須大於最小重量，且不超過上限";
			if (shippingFee < 0 || shippingFee > MaxFee)
				return $"運費必須介於 0～{MaxFee}";
			return null;
		}

		// POST: /SUP/Logistics/CreateRate
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> CreateRate(int logisticsId, decimal weightMin, decimal? weightMax, decimal shippingFee, bool isActive = true)
		{
			try
			{
				var error = ValidateRange(weightMin, weightMax, shippingFee);
				if (error != null)
					return Json(new { success = false, message = error });

				if (!await _context.SupLogistics.AnyAsync(l => l.LogisticsId == logisticsId))
					return Json(new { success = false, message = "找不到物流商" });

				var reviserId = await GetCurrentUserNumberIdAsync();
				if (reviserId == null)
					return Json(new { success = false, message = "找不到使用者資料" });

				await using var tx = await _context.Database.BeginTransactionAsync();

				var rates = await _context.SupLogisticsRates
					.Where(r => r.LogisticsId == logisticsId)
					.OrderBy(r => r.WeightMin)
					.ToListAsync();

				ApplyRange(rates, weightMin, weightMax, reviserId.Value);

				var newRate = new SupLogisticsRate
				{
					LogisticsId = logisticsId,
					WeightMin = weightMin,
					WeightMax = weightMax,
					ShippingFee = shippingFee,
					IsActive = isActive,
					Reviser = reviserId.Value,
					RevisedDate = DateTime.Now
				};
				_context.SupLogisticsRates.Add(newRate);

				await _context.SaveChangesAsync();
				await tx.CommitAsync();

				return Json(new
				{
					success = true,
					rate = new { newRate.LogisticsRateId, newRate.LogisticsId, newRate.WeightMin, newRate.WeightMax, newRate.ShippingFee, newRate.IsActive }
				});
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "新增運費區間失敗 LogisticsId={LogisticsId}", logisticsId);
				return Json(new { success = false, message = "新增運費區間失敗，請稍後再試" });
			}
		}


		// GET: /SUP/Logistics/GetLastWeightMax
		[HttpGet]
		public IActionResult GetLastWeightMax(int logisticsId)
		{
			var last = _context.SupLogisticsRates
				.Where(r => r.LogisticsId == logisticsId)
				.OrderByDescending(r => r.WeightMax ?? decimal.MaxValue)
				.FirstOrDefault();

			return Json(last?.WeightMax);
		}


		// POST: /SUP/Logistics/DeleteRate
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> DeleteRate(int rateId)
		{
			try
			{
				var reviserId = await GetCurrentUserNumberIdAsync();
				if (reviserId == null)
					return Json(new { success = false, message = "找不到使用者資料" });

				// 找出要刪除的區間
				var rate = await _context.SupLogisticsRates.FirstOrDefaultAsync(r => r.LogisticsRateId == rateId);
				if (rate == null)
					return Json(new { success = false, message = "找不到區間資料" });

				var logisticsId = rate.LogisticsId;

				// 取得同物流的所有區間，按 WeightMin 排序
				var rates = await _context.SupLogisticsRates
					.Where(r => r.LogisticsId == logisticsId && r.LogisticsRateId != rateId)
					.OrderBy(r => r.WeightMin)
					.ToListAsync();

				// 找到被刪除區間的前後區間
				var prev = rates.LastOrDefault(r => r.WeightMax <= rate.WeightMin);
				var next = rates.FirstOrDefault(r => r.WeightMin >= rate.WeightMax);

				// 自動整理前後區間，使連貫
				if (prev != null && next != null)
				{
					prev.WeightMax = next.WeightMin; // 前區間的最大重量連到下一區間最小重量
					prev.Reviser = reviserId.Value;
					prev.RevisedDate = DateTime.Now;
				}
				else if (prev != null && next == null)
				{
					prev.WeightMax = null; // 前區間接到無限大
					prev.Reviser = reviserId.Value;
					prev.RevisedDate = DateTime.Now;
				}
				else if (prev == null && next != null)
				{
					next.WeightMin = 0; // 若前面沒有區間，下一區間從 0 開始
					next.Reviser = reviserId.Value;
					next.RevisedDate = DateTime.Now;
				}

				// 刪除目標區間
				_context.SupLogisticsRates.Remove(rate);
				await _context.SaveChangesAsync();

				return Json(new { success = true, message = "刪除成功" });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "刪除運費區間失敗 RateId={RateId}", rateId);
				return Json(new { success = false, message = "刪除失敗，請稍後再試" });
			}
		}

		// 切換子表運費區間的啟用狀態
		// POST: /SUP/Logistics/ToggleRateActive
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ToggleRateActive(int id, bool isActive)
		{
			try
			{
				var rate = await _context.SupLogisticsRates.FindAsync(id);
				if (rate == null)
					return Json(new { success = false, message = "找不到該運費區間" });

				var userId = _me.Id;
				var user = await _userMgr.Users
					.AsNoTracking()
					.FirstOrDefaultAsync(u => u.Id == userId);

				if (user == null)
					return Json(new { success = false, message = "找不到使用者資料" });

				int currentUserId = user.UserNumberId;

				rate.IsActive = isActive;
				rate.Reviser = currentUserId;
				rate.RevisedDate = DateTime.Now;

				await _context.SaveChangesAsync();
				return Json(new { success = true, newStatus = isActive });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "切換運費區間狀態失敗 RateId={RateId}", id);
				return Json(new { success = false, message = "切換狀態失敗，請稍後再試" });
			}
		}

		#endregion

		#region 物流商

		// GET: /SUP/Logistics/Create
		[HttpGet]
		public IActionResult Create()
		{
			// 空物件給 Partial View 使用
			var viewModel = new LogisticsContactViewModel();
			return PartialView("~/Areas/SUP/Views/Logistics/Partials/_LogisticsFormPartial.cshtml", viewModel);
		}

		// POST: /SUP/Logistics/Create
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Create(LogisticsContactViewModel vm)
		{
			if (!ModelState.IsValid)
				return PartialView("~/Areas/SUP/Views/Logistics/Partials/_LogisticsFormPartial.cshtml", vm);

			try
			{
				var reviserId = await GetCurrentUserNumberIdAsync();
				if (reviserId == null) return Json(new { success = false, message = "找不到使用者資料" });

				// 只取表單允許的欄位，不直接繫結資料表實體
				var model = new SupLogistic
				{
					LogisticsName = vm.LogisticsName?.Trim(),
					ShippingMethod = vm.ShippingMethod?.Trim(),
					IsActive = vm.IsActive,
					Creator = reviserId.Value,
					CreatedDate = DateTime.Now,
					Reviser = reviserId.Value,
					RevisedDate = DateTime.Now
				};

				_context.SupLogistics.Add(model);
				await _context.SaveChangesAsync();

				return Json(new
				{
					success = true,
					isCreate = true,
					logistics = new { logisticsId = model.LogisticsId, logisticsName = model.LogisticsName, shippingMethod = model.ShippingMethod, isActive = model.IsActive }
				});
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "新增物流商失敗");
				return Json(new { success = false, message = "新增物流商失敗，請稍後再試" });
			}
		}


		// GET: /SUP/Logistics/Edit/1000
		[HttpGet]
		public async Task<IActionResult> Edit(int id)
		{
			var log = await _context.SupLogistics.FindAsync(id);
			if (log == null) return NotFound();

			var vm = new LogisticsContactViewModel
			{
				LogisticsId = log.LogisticsId,
				LogisticsName = log.LogisticsName,
				ShippingMethod = log.ShippingMethod,
				IsActive = log.IsActive,
			};

			ViewBag.FormAction = "Edit";
			return PartialView("~/Areas/SUP/Views/Logistics/Partials/_LogisticsFormPartial.cshtml", vm);
		}


		// POST: /SUP/Logistics/Edit/1000
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Edit(LogisticsContactViewModel vm)
		{
			if (!ModelState.IsValid)
				return PartialView("~/Areas/SUP/Views/Logistics/Partials/_LogisticsFormPartial.cshtml", vm);

			try
			{
				var logEntity = await _context.SupLogistics.FindAsync(vm.LogisticsId);
				if (logEntity == null)
					return Json(new { success = false, message = "找不到該物流商" });

				var userId = _me.Id;
				var user = await _userMgr.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
				if (user == null)
					return Json(new { success = false, message = "找不到使用者資料" });

				int currentUserId = user.UserNumberId;

				// 更新欄位
				logEntity.LogisticsName = vm.LogisticsName;
				logEntity.ShippingMethod = vm.ShippingMethod;
				logEntity.IsActive = vm.IsActive;
				logEntity.Reviser = currentUserId;
				logEntity.RevisedDate = DateTime.Now;


				_context.Update(logEntity);
				await _context.SaveChangesAsync();

				return Json(new
				{
					success = true,
					isCreate = false,
					logistics = new
					{
						logisticsId = logEntity.LogisticsId,
						logisticsName = logEntity.LogisticsName,
						shippingMethod = logEntity.ShippingMethod,
						isActive = logEntity.IsActive
					}
				});
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "修改物流商失敗 LogisticsId={LogisticsId}", vm?.LogisticsId);
				return Json(new { success = false, message = "修改物流商失敗，請稍後再試" });
			}
		}

		// GET: /SUP/Logistics/Details/1000
		[HttpGet]
		public async Task<IActionResult> Details(int id)
		{
			var log = await _context.SupLogistics
				.AsNoTracking()
				.FirstOrDefaultAsync(l => l.LogisticsId == id);

			if (log == null) return NotFound();

			// 將 SupLogistic 轉成 ViewModel
			var vm = new LogisticsContactViewModel
			{

				LogisticsId = log.LogisticsId,
				LogisticsName = log.LogisticsName,
				ShippingMethod = log.ShippingMethod,
				IsActive = log.IsActive,
				Creator = log.Creator,
				CreatedDate = log.CreatedDate,
				Reviser = log.Reviser,
				RevisedDate = log.RevisedDate
			};

			return PartialView("~/Areas/SUP/Views/Logistics/Partials/_LogisticsInfoPartial.cshtml", vm);

		}

		// POST: /SUP/Logistics/Delete
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(int id)
		{
			try
			{
				var logEntity = await _context.SupLogistics.FindAsync(id);
				if (logEntity == null)
					return Json(new { success = false, message = "找不到該物流商" });
				
				// 先檢查是否存在子資料（運費分段）
				bool hasRates = await _context.SupLogisticsRates.AnyAsync(r => r.LogisticsId == id);
				if (hasRates)
				{
					return Json(new
					{
						success = false,
						message = "該物流商仍有運費分段資料，請先刪除或轉移後再刪除物流商。"
					});
				}

				_context.SupLogistics.Remove(logEntity);
				await _context.SaveChangesAsync();
				return Json(new { success = true, message = "刪除成功" });
			}
			catch (DbUpdateException dbEx)
			{
				// 外鍵違反（例如已有訂單使用這個物流商）
				_logger.LogWarning(dbEx, "刪除物流商失敗（仍被參照）LogisticsId={LogisticsId}", id);
				return Json(new { success = false, message = "這個物流商仍被其他資料使用，不能刪除，請改用停用" });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "刪除物流商失敗 LogisticsId={LogisticsId}", id);
				return Json(new { success = false, message = "刪除失敗，請稍後再試" });
			}
		}

		// 切換物流商啟用狀態
		// POST: /SUP/Logistics/ToggleActive
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> ToggleActive(int id, bool isActive)
		{
			try
			{
				var logEntity = await _context.SupLogistics.FindAsync(id);
				if (logEntity == null)
					return Json(new { success = false, message = "找不到該物流商" });

				var userId = _me.Id;
				var user = await _userMgr.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
				if (user == null)
					return Json(new { success = false, message = "找不到使用者資料" });

				logEntity.IsActive = isActive;
				logEntity.Reviser = user.UserNumberId;
				logEntity.RevisedDate = DateTime.Now;

				await _context.SaveChangesAsync();
				return Json(new { success = true, newStatus = isActive });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "切換物流商狀態失敗 LogisticsId={LogisticsId}", id);
				return Json(new { success = false, message = "切換狀態失敗，請稍後再試" });
			}
		}

		#endregion
	}
}
