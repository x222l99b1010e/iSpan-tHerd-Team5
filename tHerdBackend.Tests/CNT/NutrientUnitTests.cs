using tHerdBackend.Core.Interfaces.CNT;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.CNT;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.CNT
{
	/// <summary>後台改了營養素的預設單位之後，已經存的數值還是原本的單位，比較與排序要先換算</summary>
	[Collection(DatabaseCollection.Name)]
	public class NutrientUnitTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Theory]
		[InlineData("g", "mg", 1500.0)]
		[InlineData("mg", "g", 0.0015)]
		[InlineData("ug", "µg", 1.5)]
		[InlineData("MG", "mg", 1.5)]
		[InlineData(null, "", 1.5)]
		[InlineData("IU", "mg", null)]
		[InlineData("kcal", "kJ", null)]
		public void 重量可以互相換算其他的不行(string? from, string? to, double? expected)
			=> Assert.Equal((decimal?)expected, NutrientUnits.Convert(1.5m, from, to));

		[Theory]
		[InlineData("IU", "I.U.")]
		[InlineData(" iu ", "I.U.")]
		[InlineData("µg", "ug")]
		[InlineData("mcg", "ug")]
		[InlineData("mg", "mg")]
		[InlineData(null, "")]
		public void 同一個單位的不同寫法存成一種(string? written, string saved)
			=> Assert.Equal(saved, NutrientUnits.Canonical(written));

		[Fact]
		public async Task 有數值換算不過去的單位不能改()
		{
			var analyte = await _data.AnalyteAsync("mg");
			await _data.FoodAsync((analyte, 900));
			await using var scope = database.NewScope();
			var service = scope.Get<IAnalyteAdminService>();
			var form = (await service.GetFormAsync(analyte.AnalyteId))!;

			form.DefaultUnit = "kcal";
			Assert.Equal(nameof(AnalyteEditDto.DefaultUnit), Assert.Single((await service.SaveAsync(form)).Errors).Field);

			form.DefaultUnit = "g";
			Assert.Empty((await service.SaveAsync(form)).Errors);
		}

		[Fact]
		public async Task 比較與排序用同一個單位()
		{
			var analyte = await _data.AnalyteAsync("mg");
			var old = await _data.FoodAsync((analyte, 900)); // 900 毫克
			await using (var scope = database.NewScope())
				await scope.Db.CntAnalytes.Where(a => a.AnalyteId == analyte.AnalyteId).ExecuteUpdateAsync(set => set.SetProperty(a => a.DefaultUnit, "g"));
			analyte.DefaultUnit = "g";
			var added = await _data.FoodAsync((analyte, 2)); // 2 公克

			await using var last = database.NewScope();
			var service = last.Get<NutritionService>();
			var compared = Assert.Single((await service.CompareAsync([old.SampleId, added.SampleId], [analyte.AnalyteId])).Analytes);
			Assert.Equal("g", compared.Unit);
			Assert.Equal([0.9m, 2m], compared.Values);

			var sorted = (await service.SearchAsync(new FoodQuery { AnalyteId = analyte.AnalyteId, PageSize = 2 })).Items;
			Assert.Equal([(added.SampleId, 2m), (old.SampleId, 0.9m)], sorted.Select(f => (f.SampleId, f.NutrientValue!.Value)));
		}
	}
}
