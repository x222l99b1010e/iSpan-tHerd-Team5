using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Infra.Models;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.CNT
{
	/// <summary>後台填的營養含量高得不尋常時，先提醒，管理者確認後才存</summary>
	[Collection(DatabaseCollection.Name)]
	public class FoodValueTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 比其他食材都高時先提醒_確認後才存()
		{
			var iron = await _data.AnalyteAsync("mg");
			await _data.FoodAsync((iron, 65.9m));
			await _data.FoodAsync((iron, 12));
			var food = await _data.FoodAsync((iron, 6.5m));

			var (changed, warnings) = await SaveAsync(food, (iron, 1659));
			Assert.Equal(0, changed);
			Assert.Equal([$"{iron.AnalyteName}：您填 1,659 mg，其他食材最高是 65.9 mg"], warnings);
			Assert.Equal(6.5m, await ValueAsync(food, iron));

			(changed, warnings) = await SaveAsync(food, confirmed: true, (iron, 1659));
			Assert.Equal(1, changed);
			Assert.Empty(warnings);
			Assert.Equal(1659, await ValueAsync(food, iron));
		}

		[Fact]
		public async Task 跟其他食材最高的一樣就直接存()
		{
			var iron = await _data.AnalyteAsync("mg");
			await _data.FoodAsync((iron, 65.9m));
			var food = await _data.FoodAsync((iron, 6.5m));

			var (changed, warnings) = await SaveAsync(food, (iron, 65.9m));

			Assert.Equal(1, changed);
			Assert.Empty(warnings);
		}

		[Theory]
		[InlineData("g", 100, "100 g")]
		[InlineData("mg", 100_000, "100,000 mg")]
		[InlineData("ug", 100_000_000, "100,000,000 ug")]
		[InlineData("kcal", 900, "900 kcal")]
		public async Task 超過每100克的上限時提醒(string unit, int limit, string text)
		{
			var analyte = await _data.AnalyteAsync(unit);
			var food = await _data.FoodAsync((analyte, 1));

			Assert.Empty((await SaveAsync(food, (analyte, limit))).Warnings);

			var warning = Assert.Single((await SaveAsync(food, (analyte, limit + 0.5m))).Warnings);
			Assert.EndsWith($"，每 100 克食材不會超過 {text}", warning);
			Assert.Equal(limit, await ValueAsync(food, analyte));
		}

		[Fact]
		public async Task 超過上限時一併寫出其他食材的最高值()
		{
			var fat = await _data.AnalyteAsync("g");
			await _data.FoodAsync((fat, 100.3m));
			var food = await _data.FoodAsync((fat, 1));

			Assert.Equal([$"{fat.AnalyteName}：您填 100.2 g，每 100 克食材不會超過 100 g，其他食材最高是 100.3 g"], (await SaveAsync(food, (fat, 100.2m))).Warnings);
		}

		[Fact]
		public async Task 一筆不尋常就整批不存()
		{
			var (iron, zinc) = (await _data.AnalyteAsync("mg"), await _data.AnalyteAsync("mg"));
			await _data.FoodAsync((iron, 50), (zinc, 50));
			var food = await _data.FoodAsync((iron, 1), (zinc, 1));

			var (_, warnings) = await SaveAsync(food, (iron, 2), (zinc, 51));

			Assert.StartsWith(zinc.AnalyteName, Assert.Single(warnings));
			Assert.Equal(1, await ValueAsync(food, iron));
			Assert.Equal(1, await ValueAsync(food, zinc));
		}

		[Fact]
		public async Task 沒有改到含量或改成留白時不提醒()
		{
			var (iron, zinc) = (await _data.AnalyteAsync("mg"), await _data.AnalyteAsync("mg"));
			await _data.FoodAsync((iron, 5), (zinc, 5));
			var food = await _data.FoodAsync((iron, 900), (zinc, 900));
			var values = await EditsAsync(food, (iron, 900), (zinc, null));
			values[0].SampleCount = 3;

			await using (var scope = database.NewScope())
			{
				var (changed, warnings) = await scope.Get<IFoodAdminService>().SaveValuesAsync(food.SampleId, values, confirmed: false);
				Assert.Equal(2, changed);
				Assert.Empty(warnings);
			}
			Assert.Null(await ValueAsync(food, zinc));
		}

		[Fact]
		public async Task 只跟同單位的比_沒有寫單位的算預設單位()
		{
			var iron = await _data.AnalyteAsync("mg");
			await RowUnitAsync(await _data.FoodAsync((iron, 5000)), "ug");
			await RowUnitAsync(await _data.FoodAsync((iron, 8)), null);
			var food = await _data.FoodAsync((iron, 1));

			Assert.Equal([$"{iron.AnalyteName}：您填 9 mg，其他食材最高是 8 mg"], (await SaveAsync(food, (iron, 9))).Warnings);
		}

		[Fact]
		public async Task 別的食材用別的重量單位時換算後再比()
		{
			var iron = await _data.AnalyteAsync("mg");
			await RowUnitAsync(await _data.FoodAsync((iron, 5000)), "ug");
			await _data.FoodAsync((iron, 2));
			var food = await _data.FoodAsync((iron, 1));

			Assert.Equal([$"{iron.AnalyteName}：您填 6 mg，其他食材最高是 5 mg"], (await SaveAsync(food, (iron, 6))).Warnings);
		}

		[Fact]
		public async Task 沒有單位也沒有別的食材可以比時直接存()
		{
			var ratio = await _data.AnalyteAsync(null);
			var food = await _data.FoodAsync((ratio, 1));

			Assert.Empty((await SaveAsync(food, (ratio, 5_000_000))).Warnings);
			Assert.Equal(5_000_000, await ValueAsync(food, ratio));
		}

		[Fact]
		public async Task 加入營養素時一樣先提醒()
		{
			var iron = await _data.AnalyteAsync("mg");
			await _data.FoodAsync((iron, 65.9m));
			var food = await _data.FoodAsync();

			Assert.Equal([$"{iron.AnalyteName}：您填 70 mg，其他食材最高是 65.9 mg"], await AddAsync(food, iron, 70, confirmed: false));
			Assert.Null(await FindAsync(food, iron));

			Assert.Empty(await AddAsync(food, iron, 70, confirmed: true));
			Assert.Equal(70, await ValueAsync(food, iron));
		}

		private Task<(int Changed, List<string> Warnings)> SaveAsync(CntSample food, params (CntAnalyte Analyte, decimal? Per100g)[] values)
			=> SaveAsync(food, confirmed: false, values);

		private async Task<(int Changed, List<string> Warnings)> SaveAsync(CntSample food, bool confirmed, params (CntAnalyte Analyte, decimal? Per100g)[] values)
		{
			var edits = await EditsAsync(food, values);
			await using var scope = database.NewScope();
			return await scope.Get<IFoodAdminService>().SaveValuesAsync(food.SampleId, edits, confirmed);
		}

		/// <summary>跟編輯頁一樣，先讀出目前的數值與版本再改含量</summary>
		private async Task<List<FoodValueDto>> EditsAsync(CntSample food, params (CntAnalyte Analyte, decimal? Per100g)[] values)
		{
			await using var scope = database.NewScope();
			var rows = (await scope.Get<IFoodAdminService>().GetValuesAsync(food.SampleId))!.Groups.SelectMany(g => g.Rows).ToList();
			return [.. values.Select(v =>
			{
				var row = rows.Single(r => r.AnalyteId == v.Analyte.AnalyteId);
				row.ValuePer100g = v.Per100g;
				return row;
			})];
		}

		private async Task<List<string>> AddAsync(CntSample food, CntAnalyte analyte, decimal per100g, bool confirmed)
		{
			await using var scope = database.NewScope();
			return await scope.Get<IFoodAdminService>().AddValueAsync(food.SampleId, new FoodValueEditDto { AnalyteId = analyte.AnalyteId, ValuePer100g = per100g }, confirmed);
		}

		private async Task RowUnitAsync(CntSample food, string? unit)
		{
			await using var scope = database.NewScope();
			await scope.Db.CntMeasurements.Where(m => m.SampleId == food.SampleId).ExecuteUpdateAsync(set => set.SetProperty(m => m.Unit, unit));
		}

		private async Task<CntMeasurement?> FindAsync(CntSample food, CntAnalyte analyte)
		{
			await using var scope = database.NewScope();
			return await scope.Db.CntMeasurements.AsNoTracking().SingleOrDefaultAsync(m => m.SampleId == food.SampleId && m.AnalyteId == analyte.AnalyteId);
		}

		private async Task<decimal?> ValueAsync(CntSample food, CntAnalyte analyte) => (await FindAsync(food, analyte))!.ValuePer100g;
	}
}
