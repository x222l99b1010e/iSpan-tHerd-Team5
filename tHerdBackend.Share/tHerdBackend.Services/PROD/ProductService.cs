using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Interfaces.Products;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Core.Models;

namespace tHerdBackend.Services.PROD
{
    public class ProductService : IProductService
    {
        private readonly IProdProductRepository _repo;
        private readonly IProdProductQueryRepository _qrepo;
        private readonly ISysCodeRepository _srepo;

        public ProductService(IProdProductRepository repo, IProdProductQueryRepository qrepo, ISysCodeRepository srepo)
        {
            _repo = repo;
            _qrepo = qrepo;
            _srepo = srepo;
        }

		// 存檔筆數上限：表單逐筆寫入，避免一次送出過多資料
		private const int MaxSkus = 100;
		private const int MaxSpecConfigs = 10;
		private const int MaxImages = 50;

		public async Task<(bool IsValid, string ErrorMessage)> ValidateProductAsync(ProdProductDetailDto dto)
		{
			string errorMessage = string.Empty;

			if (dto == null)
				return (false, "資料不完整，請重新整理後再試！");

			dto.Skus ??= new();
			dto.SpecConfigs ??= new();
			dto.Types ??= new();
			dto.Images ??= new();

			// === A. 主檔必填與長度（依資料庫欄位長度） ===
			if (dto.BrandId <= 0)
				return (false, "品牌必須選擇！");
			if (string.IsNullOrWhiteSpace(dto.ProductName))
				return (false, "商品名稱為必填！");
			if (dto.ProductName.Trim().Length > 200)
				return (false, "商品名稱不可超過 200 字！");
			if (dto.ShortDesc?.Length > 1000)
				return (false, "商品簡述不可超過 1000 字！");
			if (dto.VolumeUnit?.Length > 10)
				return (false, "體積單位資料有誤！");
			if (dto.Weight < 0)
				return (false, "重量不可為負數！");
			if (dto.VolumeCubicMeter < 0)
				return (false, "體積不可為負數！");

			// === B. 商品分類檢查 ===
			if (!dto.Types.Any())
				return (false, "至少必須選擇一個商品分類！");

			if (dto.Types.Any(t => t == null || t.ProductTypeId <= 0))
				return (false, "商品分類資料有誤，請重新選擇！");

			if (dto.Types.Count(t => t.IsPrimary) != 1)
				return (false, "商品分類中必須設定一個主分類！ (可右鍵設定)");

			// === C. 商品名稱唯一性檢查 ===
			var existing = await _repo.GetByProductNameAsync(dto.ProductName.Trim(), dto.ProductId);
			if (existing)
			{
				return (false, $"商品名稱「{dto.ProductName}」已存在，不可重複！");
			}

			// === D. 規格群組 ===
			if (dto.SpecConfigs.Count > MaxSpecConfigs)
				return (false, $"規格群組最多 {MaxSpecConfigs} 個！");

			for (int k = 0; k < dto.SpecConfigs.Count; k++)
			{
				var cfg = dto.SpecConfigs[k];
				if (cfg == null || string.IsNullOrWhiteSpace(cfg.GroupName))
					return (false, $"第 {k + 1} 個規格群組缺少名稱！");
				if (cfg.GroupName.Trim().Length > 50)
					return (false, $"第 {k + 1} 個規格群組名稱不可超過 50 字！");
			}

			if (dto.SpecConfigs.GroupBy(c => c.GroupName.Trim()).Any(g => g.Count() > 1))
				return (false, "規格群組名稱不可重複！");

			// === E. SKU ===
			if (dto.Skus.Count == 0)
				return (false, "至少需要一筆 SKU！");
			if (dto.Skus.Count > MaxSkus)
				return (false, $"SKU 最多 {MaxSkus} 筆！");
			if (dto.Skus.Any(s => s == null))
				return (false, "SKU 資料不完整，請重新整理後再試！");

			var dupSkuId = dto.Skus.Where(s => s.SkuId > 0).GroupBy(s => s.SkuId).FirstOrDefault(g => g.Count() > 1);
			if (dupSkuId != null)
				return (false, "SKU 資料重複，請重新整理後再試！");

			// 規格值查找表：既有 SKU 用 SkuId 對應；新 SKU 沒有編號，用同一個索引位置
			var optionsBySku = dto.SpecConfigs
				.Select(c => (c.SpecOptions ?? new())
					.Where(o => o != null && o.SkuId > 0)
					.GroupBy(o => o.SkuId)
					.ToDictionary(g => g.Key, g => g.First()))
				.ToList();

			foreach (var (sku, i) in dto.Skus.Select((x, i) => (x, i)))
			{
				if (string.IsNullOrWhiteSpace(sku.SpecCode))
					return (false, $"第 {i + 1} 筆 SKU 缺少規格碼！");
				if (sku.SpecCode.Trim().Length > 20)
					return (false, $"第 {i + 1} 筆 SKU 的規格碼不可超過 20 字！");
				if (sku.Barcode?.Trim().Length > 50)
					return (false, $"第 {i + 1} 筆 SKU 的條碼不可超過 50 字！");
				if (sku.ListPrice == null || sku.ListPrice <= 0)
					return (false, $"第 {i + 1} 筆 SKU 缺少原價！");
				if (sku.UnitPrice == null || sku.UnitPrice <= 0)
					return (false, $"第 {i + 1} 筆 SKU 缺少單價！");
				if (sku.SalePrice == null || sku.SalePrice <= 0)
					return (false, $"第 {i + 1} 筆 SKU 的優惠價必須大於 0！");
				if (sku.CostPrice == null || sku.CostPrice <= 0)
					return (false, $"第 {i + 1} 筆 SKU 缺少成本價！");
				if (sku.SafetyStockQty <= 0)
					return (false, $"第 {i + 1} 筆 SKU 缺少安全庫存量！");
				if (sku.ReorderPoint <= 0)
					return (false, $"第 {i + 1} 筆 SKU 缺少再訂購點！");
				if (sku.MaxStockQty <= 0)
					return (false, $"第 {i + 1} 筆 SKU 缺少最大庫存量！");
				if (sku.ShelfLifeDays < 0 || sku.ShelfLifeDays > 36500)
					return (false, $"第 {i + 1} 筆 SKU 的有效天數需介於 0～36500！");
				if (sku.StartDate == DateTime.MinValue)
					return (false, $"第 {i + 1} 筆 SKU 缺少上架日期！");
				if (sku.EndDate.HasValue && sku.EndDate.Value.Date < sku.StartDate.Date)
					return (false, $"第 {i + 1} 筆 SKU 的下架日期不可早於上架日期！");

				// === 1. 檢查 SKU 庫存層級與價格順序 ===
				if (sku.MaxStockQty < sku.ReorderPoint || sku.ReorderPoint < sku.SafetyStockQty)
				{
					errorMessage = $"第 {i + 1} 筆 SKU 的庫存設定錯誤：最大庫存 > 再訂點 > 安全庫存！";
					return (false, errorMessage);
				}

				if (!(sku.ListPrice >= sku.UnitPrice && sku.UnitPrice >= sku.SalePrice))
				{
					errorMessage = $"第 {i + 1} 筆 SKU 的價格設定錯誤：必須符合 原價 >= 單價 >= 優惠價！";
					return (false, errorMessage);
				}

				// 檢查Sku碼的規格
				for (int k = 0; k < dto.SpecConfigs.Count; k++)
				{
					var options = dto.SpecConfigs[k].SpecOptions ?? new();
					ProdSpecificationOptionDto? option;

					if (sku.SkuId > 0)
						option = optionsBySku[k].GetValueOrDefault(sku.SkuId);
					else
						option = i < options.Count && options[i] != null && options[i].SkuId == 0 ? options[i] : null;

					if (string.IsNullOrWhiteSpace(option?.OptionName))
						return (false, $"第 {i + 1} 筆 SKU 缺少規格值（規格 {k + 1}）！");
					if (option.OptionName.Trim().Length > 50)
						return (false, $"第 {i + 1} 筆 SKU 的規格值不可超過 50 字（規格 {k + 1}）！");
				}
			}

			// === 2. 檢查表單內條碼是否重複 ===
			var barcodes = dto.Skus
				.Where(s => !string.IsNullOrWhiteSpace(s.Barcode))
				.Select(s => s.Barcode!.Trim())
				.ToList();

			var dupInForm = barcodes.GroupBy(b => b).FirstOrDefault(g => g.Count() > 1);
			if (dupInForm != null)
				return (false, $"條碼「{dupInForm.Key}」在表單中重複，請輸入其他值！");

			// === 3. 檢查 DB 是否有重複條碼 ===
			var excludeSkuIds = dto.Skus.Where(s => s.SkuId > 0).Select(s => s.SkuId).ToList();

			if (barcodes.Any())
			{
				var dupDb = await _repo.GetDuplicateBarcodesAsync(barcodes, excludeSkuIds);
				if (dupDb.Any())
				{
					errorMessage = $"條碼已存在於資料庫：{string.Join("、", dupDb)}，請輸入其他值！";
					return (false, errorMessage);
				}
			}

			// === F. 圖片 ===
			if (dto.Images.Count > MaxImages)
				return (false, $"圖片最多 {MaxImages} 張！");

			return (true, errorMessage);
		}

		/// <summary>
		/// 商品完整分類清單
		/// </summary>
		/// <returns></returns>
		public async Task<List<ProdProductTypeConfigDto>> GetAllProductTypesAsync(CancellationToken ct = default)
		{
			try
			{
				return await _repo.GetAllProductTypesAsync(ct);
			}
			catch (Exception ex)
			{
				ErrorHandler.HandleErrorMsg(ex);
				throw;
			}
		}

		/// <summary>
		/// 商品完整資料清單
		/// </summary>
		/// <returns></returns>
		public async Task<IEnumerable<ProdProductQueryDto>> GetAllProductQueryListAsync(int ProductId)
        {
            try
            {
                return await _qrepo.GetAllProductQueryListAsync(ProductId);
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

        /// <summary>
        /// 商品基本資料清單
        /// </summary>
        /// <returns></returns>
        public async Task<(IEnumerable<ProdProductDto> list, int totalCount)> GetAllAsync(
            ProductFilterQueryDto query, CancellationToken ct = default)
        {
            try
            {
                return await _repo.GetAllAsync(query, ct);
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

        public async Task<ProdProductDetailDto?> GetByIdAsync(int Id, int? skuId)
        {
            try
            {
                if (Id <= 0)
                    throw new ArgumentException("ProductId must be greater than zero.");

                return await _repo.GetByIdAsync(Id, skuId);
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

        public async Task<int> CreateAsync(ProdProductDetailDto dto)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dto.ProductName))
                    throw new ArgumentException("Product name is required.");

                return await _repo.AddAsync(dto);
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

        public async Task UpdateAsync(ProdProductDetailDto dto)
        {
            try
            {
                if (dto.ProductId <= 0)
                    throw new ArgumentException("Invalid ProductId.");

                await _repo.UpdateAsync(dto);
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

        public async Task DeleteAsync(int productId)
        {
            try
            {
                if (productId <= 0)
                    throw new ArgumentException("Invalid ProductId.");

                await _repo.DeleteAsync(productId);
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

        public async Task<IEnumerable<LoadBrandOptionDto>> LoadBrandOptionsAsync()
        {
            return await _repo.LoadBrandOptionsAsync();
        }

        public async Task<IEnumerable<SysCodeDto>> GetSysCodes(string Mod, List<string> ids)
        {
            return await _srepo.GetSysCodes(Mod, ids);
        }
    }
}
