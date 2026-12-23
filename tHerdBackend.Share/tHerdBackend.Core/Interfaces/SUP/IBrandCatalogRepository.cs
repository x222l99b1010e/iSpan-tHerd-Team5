using tHerdBackend.Core.DTOs.SUP.Brand;

namespace tHerdBackend.Core.Interfaces.SUP
{
	/// <summary>前台查品牌，只看得到啟用中的品牌</summary>
	public interface IBrandCatalogRepository
	{
		/// <summary>精選品牌，沒有上架商品的不列</summary>
		Task<List<BrandCardDto>> GetFeaturedAsync(CancellationToken ct = default);

		/// <summary>賣得最好的品牌，算法和熱銷商品一樣</summary>
		Task<List<BrandCardDto>> GetTopSellingAsync(int top, CancellationToken ct = default);

		/// <summary>依名稱第一個字分組，A 到 Z 之後是 0-9；沒有品牌的字母不列</summary>
		Task<List<BrandGroupDto>> GetGroupsAsync(CancellationToken ct = default);

		/// <summary>品牌頁，不含版面；找不到或已停用時是 null</summary>
		Task<BrandPageDto?> GetPageAsync(int brandId, CancellationToken ct = default);
	}
}
