using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.UIKit.Rcl.Infrastructure;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	/// <summary>食品分類與營養素分類，兩份互不相關的清單放在同一頁</summary>
	[Area("CNT")]
	public class NutritionCategoriesController : Controller
	{
		private readonly IAnalyteAdminService _analytes;

		public NutritionCategoriesController(IAnalyteAdminService analytes) => _analytes = analytes;

		[HttpGet]
		public async Task<IActionResult> Index(CancellationToken ct)
		{
			ViewData["Food"] = await _analytes.GetCategoriesAsync(NutritionCategoryEditDto.Food, ct);
			ViewData["Analyte"] = await _analytes.GetCategoriesAsync(NutritionCategoryEditDto.Analyte, ct);
			return View();
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Save(NutritionCategoryEditDto form, CancellationToken ct)
			=> ModelState.IsValid ? this.SavedForNextPage(await _analytes.SaveCategoryAsync(form, ct)) : this.InvalidForm();

		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> Delete(string type, int id, CancellationToken ct) => this.SavedForNextPage(await _analytes.DeleteCategoryAsync(type, id, ct));
	}
}
