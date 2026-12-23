using tHerdBackend.Core.DTOs.PROD;

namespace tHerdBackend.Core.Interfaces.Products
{
	/// <summary>後台商品清單。前台的查詢見 IProductCatalogRepository</summary>
	public interface IProdProductRepository
	{
		Task<(IEnumerable<ProdProductDto> list, int totalCount)> GetAllAsync(ProductFilterQueryDto query, CancellationToken ct = default);
	}
}
