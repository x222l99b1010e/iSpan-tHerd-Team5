using tHerdBackend.Core.DTOs.PROD;

namespace tHerdBackend.Core.Interfaces.PROD
{
	/// <summary>後台商品編輯頁的讀寫</summary>
	public interface IProductEditRepository
	{
		Task<ProductEditDto?> GetAsync(int productId, CancellationToken ct = default);

		/// <summary>表單退回時，補回不在表單上的顯示資料（圖片、SKU 代碼、庫存、建檔資訊）</summary>
		Task FillDisplayAsync(ProductEditDto form, CancellationToken ct = default);

		Task<ProductOptionsDto> GetOptionsAsync(CancellationToken ct = default);

		Task<bool> NameExistsAsync(string productName, int excludeProductId, CancellationToken ct = default);

		/// <summary>已經被其他商品的 SKU 用掉的條碼</summary>
		Task<List<string>> GetUsedBarcodesAsync(IReadOnlyCollection<string> barcodes, int excludeProductId, CancellationToken ct = default);

		/// <summary>新增或修改商品，回傳商品編號</summary>
		Task<int> SaveAsync(ProductEditDto form, CancellationToken ct = default);
	}
}
