using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Interfaces.SYS;

namespace tHerdBackend.PROD.Rcl.Areas.PROD.Controllers
{
	[Area("PROD")]
	public class ProductsController : Controller
	{
		private const int MaxPageSize = 100;
		private const string DefaultVolumeUnit = "cm";

		private readonly IProductService _products;
		private readonly ISysCodeRepository _codes;

		public ProductsController(IProductService products, ISysCodeRepository codes)
		{
			_products = products;
			_codes = codes;
		}

		public async Task<IActionResult> Index(CancellationToken ct) => View(await _products.GetOptionsAsync(ct));

		/// <summary>清單資料（DataTables 伺服器分頁）</summary>
		[HttpGet]
		public async Task<IActionResult> GetProducts([FromQuery] ProductFilterQueryDto query, int draw, CancellationToken ct)
		{
			query.PageIndex = Math.Max(1, query.PageIndex);
			query.PageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
			query.Keyword = query.Keyword?.Trim();

			var (list, total) = await _products.GetAllAsync(query, ct);
			return Json(new
			{
				draw,
				recordsTotal = total,
				recordsFiltered = total,
				data = list.Select(p => new
				{
					p.ProductId, p.ProductCode, p.ProductName, p.BrandName, p.SupplierName,
					p.ProductTypeName, p.IsPublished, p.CreatorName, CreatedDate = p.CreatedDate.ToString("yyyy/MM/dd HH:mm:ss")
				})
			});
		}

		[HttpGet]
		public async Task<IActionResult> Upsert(int? id, string? returnUrl, CancellationToken ct)
		{
			var form = id.HasValue
				? await _products.GetForEditAsync(id.Value, ct)
				: new ProductEditDto { VolumeUnit = DefaultVolumeUnit, Skus = { new ProductEditSkuDto { IsActive = true } } };
			if (form == null) return NotFound();

			form.ReturnUrl = returnUrl;
			return await EditViewAsync(form, ct);
		}

		[HttpPost]
		[ValidateAntiForgeryToken]
		[RequestFormLimits(ValueCountLimit = 10_000)]   // SKU 多的商品，欄位數會超過預設的 1,024
		public async Task<IActionResult> Upsert(ProductEditDto form, CancellationToken ct)
		{
			if (ModelState.IsValid)
			{
				foreach (var error in await _products.SaveAsync(form, ct))
					ModelState.AddModelError(error.Field, error.Message);
			}

			if (!ModelState.IsValid)
			{
				await _products.FillDisplayAsync(form, ct);
				return await EditViewAsync(form, ct);
			}

			TempData["SuccessMessage"] = $"商品「{form.ProductName}」已儲存";
			return Redirect(ListUrl(form.ReturnUrl));
		}

		private async Task<IActionResult> EditViewAsync(ProductEditDto form, CancellationToken ct)
		{
			form.ReturnUrl = ListUrl(form.ReturnUrl);
			ViewData["Options"] = await _products.GetOptionsAsync(ct);
			ViewData["Units"] = (await _codes.GetSysCodes("PROD", new List<string> { "01" }))
				.Select(c => new SelectListItem(c.CodeDesc, c.CodeNo))
				.ToList();
			return View("Upsert", form);
		}

		/// <summary>回清單的網址；只接受站內網址</summary>
		private string ListUrl(string? returnUrl)
			=> Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Action(nameof(Index))!;
	}
}
