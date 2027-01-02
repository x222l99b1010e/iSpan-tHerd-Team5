using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Interfaces.Products;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common.SYS;

namespace tHerdBackend.Services.PROD
{
	public class ProductService : IProductService
	{
		public const int MaxSkus = 100;
		public const int MaxSpecGroups = 10;
		public const int MaxImages = 50;
		private const int MaxSpecValueLength = 50;

		private readonly IProdProductRepository _listRepo;
		private readonly IProductEditRepository _editRepo;
		private readonly tHerdDBContext _db;

		public ProductService(IProdProductRepository listRepo, IProductEditRepository editRepo, tHerdDBContext db)
		{
			_listRepo = listRepo;
			_editRepo = editRepo;
			_db = db;
		}

		public Task<(int Total, int Filtered, IEnumerable<ProdProductDto> Rows)> GetAllAsync(ProductFilterQueryDto query, CancellationToken ct = default)
			=> _listRepo.GetAllAsync(query, ct);

		public Task<ProductOptionsDto> GetOptionsAsync(CancellationToken ct = default) => _editRepo.GetOptionsAsync(ct);

		public Task<ProductEditDto?> GetForEditAsync(int productId, CancellationToken ct = default) => _editRepo.GetAsync(productId, ct);

		public Task FillDisplayAsync(ProductEditDto form, CancellationToken ct = default) => _editRepo.FillDisplayAsync(form, ct);

		public async Task<List<FieldError>> SaveAsync(ProductEditDto form, CancellationToken ct = default)
		{
			var errors = Check(form);

			if (await _editRepo.NameExistsAsync(form.ProductName!.Trim(), form.ProductId, ct))
				errors.Add(new(nameof(form.ProductName), "這個商品名稱已經有其他商品使用"));

			// 資料庫比對條碼不分大小寫
			var barcodes = form.Skus.Select(s => s.Barcode?.Trim()).Where(b => !string.IsNullOrEmpty(b)).Select(b => b!).ToList();
			var used = new HashSet<string>(await _editRepo.GetUsedBarcodesAsync(barcodes, form.ProductId, ct), StringComparer.OrdinalIgnoreCase);
			used.UnionWith(barcodes.GroupBy(b => b, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key));
			for (var i = 0; i < form.Skus.Count; i++)
			{
				if (form.Skus[i].Barcode is { } barcode && used.Contains(barcode.Trim()))
					errors.Add(Sku(i, nameof(ProductEditSkuDto.Barcode), $"條碼「{barcode}」重複"));
			}

			await CheckImagesAsync(form, errors, ct);

			if (errors.Count > 0) return errors;

			try
			{
				form.ProductId = await _editRepo.SaveAsync(form, ct);
			}
			catch (UserFacingException ex)
			{
				errors.Add(new(string.Empty, ex.Message));
			}
			return errors;
		}

		// 只檢查這次新加的圖片；原本就掛在商品上的不擋，改價格、庫存時不用先換圖
		private async Task CheckImagesAsync(ProductEditDto form, List<FieldError> errors, CancellationToken ct)
		{
			if (form.ImageIds.Count == 0 || form.ImageIds.Count > MaxImages) return;

			var kept = await _db.ProdProductImages.Where(i => i.ProductId == form.ProductId && i.ImgId != null).Select(i => i.ImgId!.Value).ToListAsync(ct);
			var added = form.ImageIds.Except(kept).ToList();
			var showable = await _db.SysAssetFiles.Where(f => added.Contains(f.FileId)).ShowableImages().Select(f => f.FileId).ToListAsync(ct);
			if (added.Except(showable).Any())
				errors.Add(new(nameof(form.ImageIds), AssetImages.NotImage));
		}

		private static List<FieldError> Check(ProductEditDto form)
		{
			var errors = new List<FieldError>();

			if (form.Types.Count == 0)
				errors.Add(new(nameof(form.Types), "請至少選擇一個分類"));
			else if (form.Types.Count(t => t.IsPrimary) != 1)
				errors.Add(new(nameof(form.Types), "請指定一個主分類"));

			if (form.ImageIds.Count > MaxImages)
				errors.Add(new(nameof(form.ImageIds), $"圖片最多 {MaxImages} 張"));

			if (form.SpecGroups.Count > MaxSpecGroups)
				errors.Add(new(nameof(form.SpecGroups), $"規格分類最多 {MaxSpecGroups} 個"));

			for (var j = 0; j < form.SpecGroups.Count; j++)
			{
				var name = form.SpecGroups[j].GroupName!.Trim();
				if (form.SpecGroups.Take(j).Any(g => g.GroupName!.Trim() == name))
					errors.Add(new($"{nameof(form.SpecGroups)}[{j}].{nameof(ProductEditSpecGroupDto.GroupName)}", $"規格分類「{name}」重複"));
			}

			if (form.Skus.Count == 0)
				errors.Add(new(nameof(form.Skus), "請至少新增一個 SKU"));
			else if (form.Skus.Count > MaxSkus)
				errors.Add(new(nameof(form.Skus), $"SKU 最多 {MaxSkus} 個"));

			// 整個分類都還沒填值時不擋（可能只是先建好分類）；有填就要每個 SKU 都填，前台才選得到
			var usedGroups = Enumerable.Range(0, form.SpecGroups.Count)
				.Where(j => form.Skus.Any(s => !string.IsNullOrWhiteSpace(s.SpecValues.ElementAtOrDefault(j))))
				.ToList();

			for (var i = 0; i < form.Skus.Count; i++)
			{
				var sku = form.Skus[i];

				if (sku.UnitPrice > sku.ListPrice)
					errors.Add(Sku(i, nameof(sku.UnitPrice), "單價不可高於原價"));
				if (sku.SalePrice > sku.UnitPrice)
					errors.Add(Sku(i, nameof(sku.SalePrice), "優惠價不可高於單價"));
				if (sku.ReorderPoint < sku.SafetyStockQty)
					errors.Add(Sku(i, nameof(sku.ReorderPoint), "再訂購點不可低於安全庫存量"));
				if (sku.MaxStockQty != 0 && sku.MaxStockQty < sku.ReorderPoint)
					errors.Add(Sku(i, nameof(sku.MaxStockQty), "最大庫存量不可低於再訂購點"));
				if (sku.EndDate < sku.StartDate)
					errors.Add(Sku(i, nameof(sku.EndDate), "下架日期不可早於上架日期"));

				foreach (var j in usedGroups)
				{
					var value = sku.SpecValues.ElementAtOrDefault(j)?.Trim();
					if (string.IsNullOrEmpty(value))
						errors.Add(Sku(i, $"{nameof(sku.SpecValues)}[{j}]", $"請填寫「{form.SpecGroups[j].GroupName}」"));
					else if (value.Length > MaxSpecValueLength)
						errors.Add(Sku(i, $"{nameof(sku.SpecValues)}[{j}]", $"「{form.SpecGroups[j].GroupName}」最多 {MaxSpecValueLength} 字"));
				}
			}

			return errors;
		}

		private static FieldError Sku(int index, string field, string message)
			=> new($"{nameof(ProductEditDto.Skus)}[{index}].{field}", message);
	}
}
