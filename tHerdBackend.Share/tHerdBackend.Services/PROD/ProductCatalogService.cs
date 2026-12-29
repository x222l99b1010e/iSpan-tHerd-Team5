using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Infra.Repository.PROD.Builders;

namespace tHerdBackend.Services.PROD
{
	/// <summary>前台找商品：檢查條件後查詢。標籤商品與我的收藏只是換一個範圍</summary>
	public class ProductCatalogService
	{
		private const int MaxPageSize = 60;
		private const int MaxPage = 10_000;
		private const int MaxKeywordLength = 100;
		private const int MaxBrands = 500;
		private const int MaxAttributes = 10;
		private const int MaxAttributeValues = 20;

		private readonly IProductCatalogRepository _catalog;

		public ProductCatalogService(IProductCatalogRepository catalog) => _catalog = catalog;

		public async Task<PagedResult<ProductCardDto>> SearchAsync(ProductSearchDto query, ProductScope scope, CancellationToken ct = default)
		{
			query.PageIndex = Math.Clamp(query.PageIndex, 1, MaxPage);
			query.PageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
			query.AttributeFilters?.RemoveAll(filter => filter is null);
			if (Check(query) is { } error) throw new UserFacingException(error);

			var (items, total) = await _catalog.SearchAsync(query, scope, ct);
			if (items.Count == 0 && total > 0)
			{
				// 超過最後一頁（商品變少了，或網址是舊的），改給最後一頁
				query.PageIndex = Paging.Clamp(query.PageIndex, total, query.PageSize);
				(items, total) = await _catalog.SearchAsync(query, scope, ct);
			}
			return new PagedResult<ProductCardDto>(items, total, query.PageIndex, query.PageSize);
		}

		private static string? Check(ProductSearchDto query)
		{
			if (query.Keyword?.Trim().Length > MaxKeywordLength) return $"關鍵字最多 {MaxKeywordLength} 字";
			if (query.MinPrice < 0 || query.MaxPrice < 0) return "價格不能小於 0";
			if (query.MinPrice > query.MaxPrice) return "最低價不能高於最高價";
			if (!ProductSearchSql.CanSortBy(query.SortBy)) return "不支援這種排序";
			if (query.Rating?.Any(star => star is < 1 or > 5) == true) return "星等只能是 1～5";
			if (query.ProductIds?.Count > MaxPageSize) return $"商品最多指定 {MaxPageSize} 個";
			if (query.BrandIds?.Count > MaxBrands) return $"品牌最多選 {MaxBrands} 個";
			if (query.AttributeFilters?.Count > MaxAttributes) return $"屬性最多選 {MaxAttributes} 項";
			if (query.AttributeFilters?.Any(a => a.ValueNames.Count > MaxAttributeValues) == true) return $"每項屬性最多選 {MaxAttributeValues} 個";
			return null;
		}
	}
}
