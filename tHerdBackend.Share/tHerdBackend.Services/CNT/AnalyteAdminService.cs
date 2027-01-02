using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.CNT
{
	public class AnalyteAdminService : IAnalyteAdminService
	{
		private const string NotFound = "找不到這個營養素，可能已經被刪除，請重新整理";
		private const string CategoryNotFound = "找不到這個分類，可能已經被刪除，請重新整理";
		private const int MaxUnitOptions = 50;

		private readonly tHerdDBContext _db;
		private readonly ICurrentUser _user;

		public AnalyteAdminService(tHerdDBContext db, ICurrentUser user)
		{
			_db = db;
			_user = user;
		}

		#region 營養素

		public Task<List<NutritionOptionDto>> GetCategoryOptionsAsync(CancellationToken ct = default)
			=> _db.CntAnalyteCategories.AsNoTracking().OrderBy(c => c.AnalyteCategoryId).Select(c => new NutritionOptionDto(c.AnalyteCategoryId, c.CategoryName)).ToListAsync(ct);

		public async Task<(int Total, int Filtered, List<AnalyteRowDto> Rows)> GetListAsync(AnalyteFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var analytes = _db.CntAnalytes.AsNoTracking();
			var total = await analytes.CountAsync(ct);
			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword)) analytes = analytes.Where(a => a.AnalyteName.Contains(keyword));
			if (filter.CategoryId is { } categoryId) analytes = analytes.Where(a => a.AnalyteCategoryId == categoryId);
			if (filter.Popular is { } popular) analytes = analytes.Where(a => a.IsPopular == popular);

			var sorted = list.SortBy switch
			{
				"analyteName" => analytes.Sort(a => a.AnalyteName, list.Descending),
				"isPopular" => analytes.Sort(a => a.IsPopular, list.Descending),
				"usedCount" => analytes.Sort(a => a.CntMeasurements.Count, list.Descending),
				_ => analytes.Sort(a => a.AnalyteCategoryId, list.SortBy == "categoryName" && list.Descending)
			};
			var rows = await sorted.ThenBy(a => a.AnalyteId)
				.Skip(list.Start).Take(list.Length)
				.Select(a => new AnalyteRowDto
				{
					AnalyteId = a.AnalyteId,
					AnalyteName = a.AnalyteName,
					CategoryName = a.AnalyteCategory.CategoryName,
					DefaultUnit = a.DefaultUnit,
					IsPopular = a.IsPopular,
					UsedCount = a.CntMeasurements.Count
				})
				.ToListAsync(ct);
			return (total, await analytes.CountAsync(ct), rows);
		}

		public async Task<AnalyteFormDto?> GetFormAsync(int? id, CancellationToken ct = default)
		{
			var form = new AnalyteFormDto();
			if (id != null)
			{
				var analyte = await _db.CntAnalytes.AsNoTracking().FirstOrDefaultAsync(a => a.AnalyteId == id, ct);
				if (analyte == null) return null;
				form.AnalyteId = analyte.AnalyteId;
				form.Version = VersionOf(analyte);
				form.AnalyteName = analyte.AnalyteName;
				form.AnalyteCategoryId = analyte.AnalyteCategoryId;
				form.DefaultUnit = analyte.DefaultUnit;
				form.IsPopular = analyte.IsPopular;
			}
			form.Categories = await GetCategoryOptionsAsync(ct);
			form.Units = await _db.CntAnalytes.AsNoTracking()
				.Where(a => a.DefaultUnit != null && a.DefaultUnit != "")
				.Select(a => a.DefaultUnit).Distinct().OrderBy(u => u).Take(MaxUnitOptions).ToListAsync(ct);
			return form;
		}

		private static string VersionOf(CntAnalyte analyte) => ContentVersion.Of(analyte.AnalyteName, analyte.AnalyteCategoryId, analyte.DefaultUnit, analyte.IsPopular);

		public async Task<(string Message, List<FieldError> Errors)> SaveAsync(AnalyteEditDto form, CancellationToken ct = default)
		{
			var name = form.AnalyteName.Trim();
			var unit = NutrientUnits.Canonical(form.DefaultUnit);
			CntAnalyte? analyte = null;
			if (form.AnalyteId != 0)
			{
				analyte = await _db.CntAnalytes.FirstOrDefaultAsync(a => a.AnalyteId == form.AnalyteId, ct) ?? throw new UserFacingException(NotFound);
				if (VersionOf(analyte) != form.Version) throw new UserFacingException(UserFacingException.ChangedByOthers);
			}

			if (!await _db.CntAnalyteCategories.AnyAsync(c => c.AnalyteCategoryId == form.AnalyteCategoryId, ct))
				return ("", [new FieldError(nameof(form.AnalyteCategoryId), "這個分類已經被刪除，請重新選擇")]);
			var duplicate = new List<FieldError> { new(nameof(form.AnalyteName), "同一個分類已經有同名、同單位的營養素") };
			if (await _db.CntAnalytes.AnyAsync(a => a.AnalyteId != form.AnalyteId && a.AnalyteCategoryId == form.AnalyteCategoryId
				&& a.AnalyteName == name && (a.DefaultUnit ?? "") == unit, ct)) return ("", duplicate);

			if (analyte != null && await UnconvertibleAsync(analyte, unit, ct) is { } problem)
				return ("", [new FieldError(nameof(form.DefaultUnit), problem)]);

			if (analyte == null)
			{
				analyte = new CntAnalyte { Creator = _user.UserNumberId, CreatedDate = TaiwanTime.Now };
				_db.CntAnalytes.Add(analyte);
			}
			else
			{
				analyte.Reviser = _user.UserNumberId;
				analyte.RevisedDate = TaiwanTime.Now;
			}
			analyte.AnalyteName = name;
			analyte.AnalyteCategoryId = form.AnalyteCategoryId!.Value;
			// 沒有單位的舊資料有的存 NULL、有的存空字串，沒改就不動
			if ((analyte.DefaultUnit ?? "") != unit) analyte.DefaultUnit = unit.Length == 0 ? null : unit;
			analyte.IsPopular = form.IsPopular;
			try
			{
				await _db.SaveChangesAsync(ct);
			}
			catch (Exception ex) when (SqlErrors.IsDuplicate(ex))
			{
				return ("", duplicate);
			}
			return ($"營養素「{name}」已儲存", []);
		}

		/// <summary>改了預設單位之後，前台比較與排行換算不過去的數值有幾筆；沒有問題是 null</summary>
		private async Task<string?> UnconvertibleAsync(CntAnalyte analyte, string unit, CancellationToken ct)
		{
			var current = NutrientUnits.Canonical(analyte.DefaultUnit);
			if (current.Equals(unit, StringComparison.OrdinalIgnoreCase)) return null;

			var used = await _db.CntMeasurements.Where(m => m.AnalyteId == analyte.AnalyteId && m.ValuePer100g != null)
				.GroupBy(m => m.Unit).Select(g => new { Unit = g.Key, Count = g.Count() }).ToListAsync(ct);
			// 沒寫單位的數值跟著預設單位走，不用換算
			var lost = used.Where(u => !string.IsNullOrWhiteSpace(u.Unit) && NutrientUnits.Convert(1, u.Unit, unit) == null
				&& NutrientUnits.Convert(1, u.Unit, current) != null).Sum(u => u.Count);
			return lost == 0 ? null : $"有 {lost} 筆數值沒辦法換算成「{(unit.Length == 0 ? "沒有單位" : unit)}」，改了之後前台的比較與排行會看不到它們";
		}

		public async Task<string> DeleteAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
		{
			var analytes = await _db.CntAnalytes.AsNoTracking().Where(a => ids.Contains(a.AnalyteId))
				.Select(a => new { a.AnalyteId, a.AnalyteName, Used = a.CntMeasurements.Count })
				.ToListAsync(ct);
			if (analytes.Count == 0) throw new UserFacingException(NotFound);

			var kept = analytes.Where(a => a.Used > 0).Select(a => $"「{a.AnalyteName}」有 {a.Used:N0} 個食材在用").ToList();
			var reason = kept.Count == 0 ? "" : $"{string.Join('\n', kept)}\n這些不能刪除";
			var removable = analytes.Where(a => a.Used == 0).Select(a => a.AnalyteId).ToList();
			if (removable.Count == 0) throw new UserFacingException(reason);
			try
			{
				await _db.CntAnalytes.Where(a => removable.Contains(a.AnalyteId)).ExecuteDeleteAsync(ct);
			}
			catch (Exception ex) when (SqlErrors.IsForeignKey(ex))
			{
				throw new UserFacingException("營養素剛好被用到了，請重新整理後再試");
			}
			return $"已刪除 {removable.Count} 個營養素" + (reason.Length == 0 ? "" : "\n" + reason);
		}

		#endregion

		#region 分類

		public Task<List<NutritionCategoryRowDto>> GetCategoriesAsync(string type, CancellationToken ct = default)
			=> type == NutritionCategoryEditDto.Food
				? _db.CntFoodCategories.AsNoTracking().OrderBy(c => c.CategoryId).Select(c => new NutritionCategoryRowDto(c.CategoryId, c.CategoryName, c.CntSamples.Count)).ToListAsync(ct)
				: _db.CntAnalyteCategories.AsNoTracking().OrderBy(c => c.AnalyteCategoryId).Select(c => new NutritionCategoryRowDto(c.AnalyteCategoryId, c.CategoryName, c.CntAnalytes.Count)).ToListAsync(ct);

		public async Task<(string Message, List<FieldError> Errors)> SaveCategoryAsync(NutritionCategoryEditDto form, CancellationToken ct = default)
		{
			var name = form.Name.Trim();
			if (name.Length > form.MaxLength) return ("", [new FieldError(nameof(form.Name), $"分類名稱最多 {form.MaxLength} 字")]);
			var duplicate = new List<FieldError> { new(nameof(form.Name), $"已經有「{name}」這個分類") };

			if (form.Type == NutritionCategoryEditDto.Food)
			{
				if (await _db.CntFoodCategories.AnyAsync(c => c.CategoryName == name && c.CategoryId != form.Id, ct)) return ("", duplicate);
				var row = form.Id == 0 ? _db.CntFoodCategories.Add(new CntFoodCategory()).Entity
					: await _db.CntFoodCategories.FirstOrDefaultAsync(c => c.CategoryId == form.Id, ct) ?? throw new UserFacingException(CategoryNotFound);
				row.CategoryName = name;
			}
			else
			{
				if (await _db.CntAnalyteCategories.AnyAsync(c => c.CategoryName == name && c.AnalyteCategoryId != form.Id, ct)) return ("", duplicate);
				var row = form.Id == 0 ? _db.CntAnalyteCategories.Add(new CntAnalyteCategory()).Entity
					: await _db.CntAnalyteCategories.FirstOrDefaultAsync(c => c.AnalyteCategoryId == form.Id, ct) ?? throw new UserFacingException(CategoryNotFound);
				row.CategoryName = name;
			}
			try
			{
				await _db.SaveChangesAsync(ct);
			}
			catch (Exception ex) when (SqlErrors.IsDuplicate(ex))
			{
				return ("", duplicate);
			}
			return ($"分類「{name}」已儲存", []);
		}

		public async Task<string> DeleteCategoryAsync(string type, int id, CancellationToken ct = default)
		{
			int deleted;
			try
			{
				deleted = type == NutritionCategoryEditDto.Food
					? await _db.CntFoodCategories.Where(c => c.CategoryId == id).ExecuteDeleteAsync(ct)
					: await _db.CntAnalyteCategories.Where(c => c.AnalyteCategoryId == id).ExecuteDeleteAsync(ct);
			}
			catch (Exception ex) when (SqlErrors.IsForeignKey(ex))
			{
				throw new UserFacingException($"還有{(type == NutritionCategoryEditDto.Food ? "食材" : "營養素")}在用這個分類，不能刪除");
			}
			return deleted == 0 ? throw new UserFacingException(CategoryNotFound) : "分類已刪除";
		}

		#endregion
	}
}
