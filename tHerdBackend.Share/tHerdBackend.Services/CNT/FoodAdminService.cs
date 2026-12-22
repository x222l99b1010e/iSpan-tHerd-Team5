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
	public class FoodAdminService : IFoodAdminService
	{
		private const string NotFound = "找不到這個食材，可能已經被刪除，請重新整理";
		private const string ValueNotFound = "有營養數值已經被別人刪除，請重新整理頁面";

		/// <summary>資料庫欄位是 decimal(18,6)</summary>
		private const decimal MaxValue = 999_999_999_999m;
		private const int ValueDecimals = 6;

		/// <summary>匯入的資料用這個字代表沒有重量</summary>
		private const string NoWeight = "0.0克";

		private readonly tHerdDBContext _db;
		private readonly ICurrentUser _user;

		public FoodAdminService(tHerdDBContext db, ICurrentUser user)
		{
			_db = db;
			_user = user;
		}

		#region 查詢

		public Task<List<NutritionOptionDto>> GetCategoriesAsync(CancellationToken ct = default)
			=> _db.CntFoodCategories.AsNoTracking().OrderBy(c => c.CategoryId).Select(c => new NutritionOptionDto(c.CategoryId, c.CategoryName)).ToListAsync(ct);

		public Task<List<NutritionOptionDto>> GetDataTypesAsync(CancellationToken ct = default)
			=> _db.CntDataTypes.AsNoTracking().OrderBy(t => t.DataTypeId).Select(t => new NutritionOptionDto(t.DataTypeId, t.TypeName)).ToListAsync(ct);

		public async Task<(int Total, int Filtered, List<FoodRowDto> Rows)> GetListAsync(FoodFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var foods = _db.CntSamples.AsNoTracking();
			var total = await foods.CountAsync(ct);
			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword))
				foods = foods.Where(s => s.SampleName.Contains(keyword) || s.AliasName.Contains(keyword) || s.SampleNameEn.Contains(keyword) || s.IntegrationCode.Contains(keyword));
			if (filter.CategoryId is { } categoryId) foods = foods.Where(s => s.CategoryId == categoryId);
			if (filter.DataTypeId is { } dataTypeId) foods = foods.Where(s => s.DataTypeId == dataTypeId);

			var sorted = list.SortBy switch
			{
				"sampleName" => foods.Sort(s => s.SampleName, list.Descending),
				"categoryName" => foods.Sort(s => s.Category.CategoryName, list.Descending),
				"changedDate" => foods.Sort(s => s.RevisedDate ?? s.CreatedDate, list.Descending),
				_ => foods.Sort(s => s.IntegrationCode, list.SortBy == "integrationCode" && list.Descending)
			};
			var rows = await sorted.ThenByDescending(s => s.SampleId)
				.Skip(list.Start).Take(list.Length)
				.Select(s => new FoodRowDto
				{
					SampleId = s.SampleId,
					IntegrationCode = s.IntegrationCode,
					SampleName = s.SampleName,
					AliasName = s.AliasName,
					CategoryName = s.Category.CategoryName,
					DataTypeName = s.DataType.TypeName,
					FilledCount = s.CntMeasurements.Count(m => m.ValuePer100g != null),
					ValueCount = s.CntMeasurements.Count,
					ChangedDate = s.RevisedDate ?? s.CreatedDate
				})
				.ToListAsync(ct);
			return (total, await foods.CountAsync(ct), rows);
		}

		public async Task<FoodFormDto?> GetFormAsync(int? id, CancellationToken ct = default)
		{
			var form = new FoodFormDto();
			if (id != null)
			{
				var food = await _db.CntSamples.AsNoTracking().FirstOrDefaultAsync(s => s.SampleId == id, ct);
				if (food == null) return null;
				Fill(form, food);
			}
			form.Categories = await GetCategoriesAsync(ct);
			form.DataTypes = await GetDataTypesAsync(ct);
			return form;
		}

		private static void Fill(FoodEditDto form, CntSample food)
		{
			form.SampleId = food.SampleId;
			form.Version = VersionOf(food);
			form.IntegrationCode = food.IntegrationCode;
			form.SampleName = food.SampleName;
			form.AliasName = food.AliasName;
			form.SampleNameEn = food.SampleNameEn;
			form.ContentDesc = food.ContentDesc;
			form.CategoryId = food.CategoryId;
			form.DataTypeId = food.DataTypeId;
			form.WasteRate = food.WasteRate;
		}

		public async Task<FoodDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default)
		{
			var food = await _db.CntSamples.AsNoTracking().Include(s => s.Category).Include(s => s.DataType).FirstOrDefaultAsync(s => s.SampleId == id, ct);
			if (food == null) return null;
			var details = new FoodDetailsDto
			{
				CategoryName = food.Category.CategoryName,
				DataTypeName = food.DataType.TypeName,
				Values = await LoadValuesAsync(id, ct)
			};
			Fill(details.Food, food);
			return details;
		}

		public async Task<FoodValuesDto?> GetValuesAsync(int id, CancellationToken ct = default)
		{
			if (!await _db.CntSamples.AnyAsync(s => s.SampleId == id, ct)) return null;
			var values = await LoadValuesAsync(id, ct);
			values.Missing = await _db.CntAnalytes.AsNoTracking()
				.Where(a => !a.CntMeasurements.Any(m => m.SampleId == id))
				.OrderBy(a => a.AnalyteCategoryId).ThenBy(a => a.AnalyteId)
				.Select(a => new NutritionOptionDto(a.AnalyteId,
					a.AnalyteCategory.CategoryName + "／" + a.AnalyteName + (a.DefaultUnit == null || a.DefaultUnit == "" ? "" : "（" + a.DefaultUnit + "）")))
				.ToListAsync(ct);
			return values;
		}

		private async Task<FoodValuesDto> LoadValuesAsync(int id, CancellationToken ct)
		{
			var rows = await _db.CntMeasurements.AsNoTracking()
				.Where(m => m.SampleId == id)
				.OrderBy(m => m.Analyte.AnalyteCategoryId).ThenBy(m => m.AnalyteId)
				.Select(m => new { Row = m, m.Analyte.AnalyteName, m.Analyte.DefaultUnit, m.Analyte.AnalyteCategory.CategoryName })
				.ToListAsync(ct);
			return new FoodValuesDto
			{
				SampleId = id,
				// 同一個食材的數值共用一個單位重量
				UnitWeight = rows.Select(r => r.Row.ServingWeightTxt).FirstOrDefault(w => !string.IsNullOrEmpty(w) && w != NoWeight),
				Groups = rows.GroupBy(r => r.CategoryName)
					.Select(g => new FoodValueGroupDto(g.Key, g.Select(r => new FoodValueDto
					{
						MeasurementId = r.Row.MeasurementId,
						AnalyteId = r.Row.AnalyteId,
						Version = VersionOf(r.Row),
						AnalyteName = r.AnalyteName,
						Unit = string.IsNullOrEmpty(r.Row.Unit) ? r.DefaultUnit : r.Row.Unit,
						ValuePer100g = r.Row.ValuePer100g,
						SampleCount = r.Row.SampleCount,
						StdDev = r.Row.StdDev,
						ValuePerServing = r.Row.ValuePerServing
					}).ToList()))
					.ToList()
			};
		}

		/// <summary>只算基本資料：改營養數值也會更新異動時間，不能拿來比</summary>
		private static string VersionOf(CntSample food) => ContentVersion.Of(food.SampleName, food.AliasName, food.SampleNameEn, food.ContentDesc, food.CategoryId, food.DataTypeId, food.WasteRate);

		private static string VersionOf(CntMeasurement row) => ContentVersion.Of(row.ValuePer100g, row.SampleCount, row.StdDev, row.ValuePerServing);

		#endregion

		#region 基本資料

		public Task<(int SampleId, string? Version, List<FieldError> Errors)> SaveAsync(FoodEditDto form, CancellationToken ct = default)
			=> _db.InTransactionAsync<(int, string?, List<FieldError>)>(async () =>
			{
				CntSample? food = null;
				if (form.SampleId != 0)
				{
					food = await LockFoodAsync(form.SampleId, ct);
					if (VersionOf(food) != form.Version) throw new UserFacingException(UserFacingException.ChangedByOthers);
				}

				var errors = new List<FieldError>();
				if (!await _db.CntFoodCategories.AnyAsync(c => c.CategoryId == form.CategoryId, ct)) errors.Add(new FieldError(nameof(form.CategoryId), "這個分類已經被刪除，請重新選擇"));
				if (!await _db.CntDataTypes.AnyAsync(t => t.DataTypeId == form.DataTypeId, ct)) errors.Add(new FieldError(nameof(form.DataTypeId), "請選擇資料類別"));
				var duplicate = new FieldError(nameof(form.IntegrationCode), "這個整合編號已經有食材在用");
				if (food == null && await _db.CntSamples.AnyAsync(s => s.IntegrationCode == form.IntegrationCode, ct)) errors.Add(duplicate);
				if (errors.Count > 0) return (0, null, errors);

				if (food == null)
				{
					food = new CntSample { IntegrationCode = form.IntegrationCode, Creator = _user.UserNumberId, CreatedDate = TaiwanTime.Now };
					_db.CntSamples.Add(food);
				}
				else
				{
					Touch(food);
				}
				food.SampleName = form.SampleName.Trim();
				food.AliasName = Clean(form.AliasName);
				food.SampleNameEn = Clean(form.SampleNameEn);
				food.ContentDesc = Clean(form.ContentDesc);
				food.CategoryId = form.CategoryId!.Value;
				food.DataTypeId = form.DataTypeId!.Value;
				food.WasteRate = form.WasteRate is { } rate ? Math.Round(rate, 2) : null;
				try
				{
					await _db.SaveChangesAsync(ct);
				}
				catch (Exception ex) when (SqlErrors.IsDuplicate(ex))
				{
					throw new UserFacingException(duplicate.Message, duplicate.Field);
				}
				// 小數位數以資料庫存的為準，版本才會和下次讀出來的一樣
				await _db.Entry(food).ReloadAsync(ct);
				return (food.SampleId, VersionOf(food), errors);
			}, ct);

		private async Task<CntSample> LockFoodAsync(int id, CancellationToken ct)
			=> await _db.CntSamples.FromSql($"SELECT * FROM CNT_Sample WITH (UPDLOCK) WHERE SampleId = {id}").FirstOrDefaultAsync(ct) ?? throw new UserFacingException(NotFound);

		private void Touch(CntSample food)
		{
			food.Reviser = _user.UserNumberId;
			food.RevisedDate = TaiwanTime.Now;
		}

		private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

		public Task<string> DeleteAsync(int id, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var food = await LockFoodAsync(id, ct);
				var values = await _db.CntMeasurements.Where(m => m.SampleId == id).ExecuteDeleteAsync(ct);
				await _db.CntSamples.Where(s => s.SampleId == id).ExecuteDeleteAsync(ct);
				return $"已刪除「{food.SampleName}」和它的 {values} 筆營養數值";
			}, ct);

		#endregion

		#region 營養數值

		public Task<int> SaveValuesAsync(int id, IReadOnlyCollection<FoodValueEditDto> values, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				if (values.Count == 0) throw new UserFacingException("沒有要儲存的修改");
				if (values.Count > FoodValueEditDto.MaxPerSave) throw new UserFacingException($"一次最多儲存 {FoodValueEditDto.MaxPerSave} 筆");

				var food = await LockFoodAsync(id, ct);
				var rows = await _db.CntMeasurements.Include(m => m.Analyte).Where(m => m.SampleId == id).ToDictionaryAsync(m => m.MeasurementId, ct);
				var (user, now, changed) = (_user.UserNumberId, TaiwanTime.Now, 0);
				foreach (var value in values)
				{
					if (!rows.TryGetValue(value.MeasurementId, out var row)) throw new UserFacingException(ValueNotFound);
					if (VersionOf(row) != value.Version) throw new UserFacingException($"「{row.Analyte.AnalyteName}」剛被別人修改過，這次沒有存檔。請先記下您改的數字，重新整理頁面再修改");
					Apply(value, row);
					if (!_db.Entry(row).Properties.Any(p => p.IsModified)) continue;
					row.Reviser = user;
					row.RevisedDate = now;
					changed++;
				}
				if (changed == 0) return 0;
				Touch(food);
				await _db.SaveChangesAsync(ct);
				return changed;
			}, ct);

		public Task AddValueAsync(int id, FoodValueEditDto value, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var food = await LockFoodAsync(id, ct);
				var analyte = await _db.CntAnalytes.AsNoTracking().FirstOrDefaultAsync(a => a.AnalyteId == value.AnalyteId, ct) ?? throw new UserFacingException("請選擇營養素");
				if (await _db.CntMeasurements.AnyAsync(m => m.SampleId == id && m.AnalyteId == value.AnalyteId, ct))
					throw new UserFacingException($"這個食材已經有「{analyte.AnalyteName}」，請直接修改");

				var row = new CntMeasurement { SampleId = id, AnalyteId = analyte.AnalyteId, Unit = analyte.DefaultUnit, Creator = _user.UserNumberId, CreatedDate = TaiwanTime.Now };
				Apply(value, row);
				_db.CntMeasurements.Add(row);
				Touch(food);
				await _db.SaveChangesAsync(ct);
				return true;
			}, ct);

		public Task DeleteValueAsync(int id, long measurementId, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var food = await LockFoodAsync(id, ct);
				if (await _db.CntMeasurements.Where(m => m.MeasurementId == measurementId && m.SampleId == id).ExecuteDeleteAsync(ct) == 0) throw new UserFacingException(ValueNotFound);
				Touch(food);
				await _db.SaveChangesAsync(ct);
				return true;
			}, ct);

		private static void Apply(FoodValueEditDto value, CntMeasurement row)
		{
			row.ValuePer100g = Check(value.ValuePer100g);
			row.SampleCount = value.SampleCount is null or >= 0 ? value.SampleCount : throw new UserFacingException("樣本數不能是負數");
			row.StdDev = Check(value.StdDev);
			row.ValuePerServing = Check(value.ValuePerServing);
		}

		private static decimal? Check(decimal? value) => value switch
		{
			null => null,
			< 0 or > MaxValue => throw new UserFacingException($"含量與標準差要介於 0 到 {MaxValue:N0}"),
			_ => Math.Round(value.Value, ValueDecimals)
		};

		#endregion
	}
}
