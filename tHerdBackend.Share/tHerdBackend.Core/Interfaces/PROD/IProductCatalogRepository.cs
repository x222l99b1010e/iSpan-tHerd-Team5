using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.DTOs.PROD.sup;

namespace tHerdBackend.Core.Interfaces.PROD
{
	/// <summary>前台看得到的商品</summary>
	public interface IProductCatalogRepository
	{
		/// <summary>頁碼、每頁筆數與各種上限由呼叫端先檢查</summary>
		Task<(List<ProductCardDto> Items, int Total)> SearchAsync(ProductSearchDto query, ProductScope scope, CancellationToken ct = default);

		/// <summary>沒有這個商品或已經下架時是 null</summary>
		Task<ProductDetailDto?> GetDetailAsync(int productId, CancellationToken ct = default);

		Task<ProductCategoryDto?> GetCategoryAsync(int productTypeId, CancellationToken ct = default);

		/// <summary>篩選欄的品牌，只列有上架商品的</summary>
		Task<List<SupBrandsDto>> GetBrandsAsync(CancellationToken ct = default);

		/// <summary>篩選欄可以選的屬性與選項，只列有上架商品用到的</summary>
		Task<List<AttributeWithOptionsDto>> GetFilterAttributesAsync(CancellationToken ct = default);
	}
}
