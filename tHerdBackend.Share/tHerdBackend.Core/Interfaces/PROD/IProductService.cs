using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.PROD;

namespace tHerdBackend.Core.Interfaces.PROD
{
	/// <summary>後台商品清單與編輯</summary>
	public interface IProductService
	{
		Task<(IEnumerable<ProdProductDto> list, int totalCount)> GetAllAsync(ProductFilterQueryDto query, CancellationToken ct = default);
		Task<ProductOptionsDto> GetOptionsAsync(CancellationToken ct = default);

		Task<ProductEditDto?> GetForEditAsync(int productId, CancellationToken ct = default);
		Task FillDisplayAsync(ProductEditDto form, CancellationToken ct = default);

		/// <summary>
		/// 檢查欄位之間與資料庫相關的規則，都通過才存檔。單一欄位的必填、長度、範圍由模型上的標註檢查。
		/// 回傳空清單代表已存檔。
		/// </summary>
		Task<List<FieldError>> SaveAsync(ProductEditDto form, CancellationToken ct = default);
	}
}
