using tHerdBackend.Core.DTOs.PROD;

namespace tHerdBackend.Core.Interfaces.Products
{
	/// <summary>後台商品清單。前台的查詢見 IProductCatalogRepository</summary>
	public interface IProdProductRepository
	{
		Task<(int Total, int Filtered, IEnumerable<ProdProductDto> Rows)> GetAllAsync(ProductFilterQueryDto query, CancellationToken ct = default);
	}
}
