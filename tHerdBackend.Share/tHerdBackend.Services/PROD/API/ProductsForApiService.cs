using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.DTOs.PROD.ord;
using tHerdBackend.Core.DTOs.PROD.sup;
using tHerdBackend.Core.DTOs.PROD.user;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Interfaces.Products;
using tHerdBackend.Infra.Repository.PROD.Builders;

namespace tHerdBackend.Services.PROD.API
{
    public class ProductsForApiService : IProductsForApiService
	{
        private readonly IProdProductRepository _repo;
		private readonly IShoppingCartRepository _srepo;
        private readonly IProdProductFilterRepository _frepo;

        // 伺服器端「單頁最大筆數」卡控（前台搜尋頁一頁 40 筆）
        private const int MaxPageSize = 60;

        public ProductsForApiService(IProdProductRepository repo, IShoppingCartRepository srepo, IProdProductFilterRepository frepo)
        {
            _repo = repo;
			_srepo = srepo;
            _frepo = frepo;
        }

        /// <summary>
        /// 前台: 依傳入條件，取得產品清單
        /// </summary>
        /// <param name="query">查詢條件</param>
        /// <param name="ct">連線</param>
        /// <returns></returns>
        public async Task<PagedResult<ProdProductSearchDto>> GetFrontProductListAsync(
            ProductFrontFilterQueryDto query, CancellationToken ct = default)
        {
            if (query == null)
                throw new UserFacingException("查詢條件不可為空");

            // 參數防呆 + 卡控：夾過的值寫回 query，Repository 才會用到
            query.PageIndex = Math.Max(1, query.PageIndex);
            query.PageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);

            // 前台只查上架商品
            query.IsPublished = true;

            if (query.ProductIdList?.Count > ProductFrontQueryBuilder.MaxIdList
                || query.BrandIds?.Count > ProductFrontQueryBuilder.MaxIdList)
                throw new UserFacingException($"商品或品牌最多指定 {ProductFrontQueryBuilder.MaxIdList} 個");

            if (query.AttributeFilters?.Count > ProductFrontQueryBuilder.MaxAttributeFilters
                || query.AttributeFilters?.Any(a => a.ValueNames?.Count > ProductFrontQueryBuilder.MaxAttributeValues) == true)
                throw new UserFacingException($"屬性篩選最多 {ProductFrontQueryBuilder.MaxAttributeFilters} 項，每項最多 {ProductFrontQueryBuilder.MaxAttributeValues} 個值");

            try
            {
                // 查詢商品基本資料
                var (list, total) = await _repo.GetAllFrontAsync(query, ct);

                // 回傳分頁結果
                return new PagedResult<ProdProductSearchDto>
                {
                    TotalCount = total,
                    PageIndex = query.PageIndex,
                    PageSize = query.PageSize,
                    Items = list?.ToList() ?? [] // 若 list 是 null，就給空集合
                };
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

        /// <summary>
        /// 查詢商品詳細
        /// </summary>
        /// <param name="id">商品編號</param>
        /// <param name="ct"></param>
        /// <returns></returns>
        public async Task<ProdProductDetailDto?> GetFrontProductListAsync(int id, int? skuId, CancellationToken ct = default)
        {
            try
            {
                if (id <= 0) return null;

                // 查詢商品詳細（與後台共用同一個查詢）
                var item = await _repo.GetByIdAsync(id, skuId, ct);

                // 前台只看得到上架商品
                if (item == null || !item.IsPublished) return null;

                HideInternalFields(item);
                return item;
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

        /// <summary>
        /// 前台商品明細：只留啟用且在上下架日期內的 SKU，
        /// 拿掉成本價、庫存管理數值、供應商與建立／修改人員（這些只有後台需要）
        /// </summary>
        private static void HideInternalFields(ProdProductDetailDto item)
        {
            var now = DateTime.Now;
            var today = TaiwanTime.Today;

            item.Skus = (item.Skus ?? new())
                .Where(s => s.IsActive && s.StartDate <= now && (s.EndDate == null || s.EndDate >= today))
                .ToList();

            foreach (var s in item.Skus)
            {
                s.CostPrice = null;
                s.SafetyStockQty = 0;
                s.ReorderPoint = 0;
                s.MaxStockQty = 0;
            }

            // 規格選項只留對應到可售 SKU 的
            var skuIds = item.Skus.Select(s => s.SkuId).ToHashSet();
            foreach (var cfg in item.SpecConfigs ?? new())
                cfg.SpecOptions = cfg.SpecOptions?.Where(o => skuIds.Contains(o.SkuId)).ToList();

            // 主要價格改用可售的 SKU
            var main = item.Skus.FirstOrDefault(s => s.SkuId == item.MainSkuId) ?? item.Skus.FirstOrDefault();
            item.ListPrice = main?.ListPrice;
            item.UnitPrice = main?.UnitPrice;
            item.SalePrice = main?.SalePrice;

            item.SupplierId = 0;
            item.SupplierName = null!;
            item.Creator = 0;
            item.CreatorNm = null;
            item.Reviser = null;
            item.ReviserNm = null!;
        }

        /// <summary>
        /// 取得商品分類樹狀結構（含子分類）
        /// 用於前台 MegaMenu 或分類篩選
        /// </summary>
        /// <returns></returns>
        public async Task<IEnumerable<ProductTypeTreeDto>> GetProductTypeTreeAsync(int? id, CancellationToken ct = default)
        {
            try
            {
                // 查詢商品詳細
                var item = await _repo.GetProductTypeTreeAsync(id, ct);

                // 回傳分頁結果
                return item;
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

		/// <summary>
		/// 新增購物車
		/// </summary>
		/// <param name="dto"></param>
		/// <param name="ct"></param>
		/// <returns></returns>
		public async Task<int> AddShoppingCartAsync(AddToCartDto dto, CancellationToken ct = default)
		{
			try
			{
				// 新增購物車
				var item = await _srepo.AddShoppingCartAsync(dto, ct);

				return item;
			}
			catch (Exception ex) when (ex is not UserFacingException)
			{
				ErrorHandler.HandleErrorMsg(ex);
				throw;
			}
		}

        /// <summary>
        /// 查詢購物車數量
        /// </summary>
        /// <param name="userNumberId"></param>
        /// <param name="sessionId"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        public async Task<dynamic?> GetCartSummaryAsync(int? userNumberId, string? sessionId, CancellationToken ct = default)
        {
            try
            {
                var item = await _srepo.GetCartSummaryAsync(userNumberId, sessionId, ct);

                return item;
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

        /// <summary>
        /// 取得所有啟用品牌清單（前台使用）
        /// </summary>
        /// <returns></returns>
        public async Task<List<SupBrandsDto>> GetBrandsAll()
        {
            try
            {
                return await _frepo.GetBrandsAll();
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

        /// <summary>
        /// 搜尋品牌名稱（關鍵字）
        /// </summary>
        /// <returns></returns>
        public async Task<List<SupBrandsDto>> SearchBrands(string keyword)
        {
            try
            {
                return await _frepo.SearchBrands(keyword);
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

        public async Task<List<AttributeWithOptionsDto>> GetFilterAttributesAsync(CancellationToken ct = default)
        {
            try
            {
                return await _frepo.GetFilterAttributesAsync(ct);
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

		public async Task<(bool IsLiked, string Message)> ToggleLikeAsync(int userNumberId, int productId, CancellationToken ct = default)
		{
			try
			{
				return await _repo.ToggleLikeAsync(userNumberId, productId, ct);
			}
			catch (Exception ex)
			{
				ErrorHandler.HandleErrorMsg(ex);
				throw;
			}
		}

		public async Task<bool> HasUserLikedProductAsync(int userNumberId, int productId, CancellationToken ct = default)
		{
			try
			{
				return await _repo.HasUserLikedProductAsync(userNumberId, productId, ct);
			}
			catch (Exception ex)
			{
				ErrorHandler.HandleErrorMsg(ex);
				throw;
			}
		}

		public async Task<ProductStatsDto> GetProductStats(int productId)
		{
			try
			{
				return await _repo.GetProductStats(productId);
			}
			catch (Exception ex)
			{
				ErrorHandler.HandleErrorMsg(ex);
				throw;
			}
		}

        public async Task<bool> HasUserPurchasedProductAsync(int userNumberId, int productId, CancellationToken ct)
        {
            try
            {
                return await _repo.HasUserPurchasedProductAsync(userNumberId, productId, ct);
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }

        public async Task<(bool Success, string Message)> SubmitReviewAsync(int userNumberId, SubmitReviewDto dto, CancellationToken ct)
        {
            try
            {
                return await _repo.SubmitReviewAsync(userNumberId, dto, ct);
            }
            catch (Exception ex)
            {
                ErrorHandler.HandleErrorMsg(ex);
                throw;
            }
        }
    }
}
