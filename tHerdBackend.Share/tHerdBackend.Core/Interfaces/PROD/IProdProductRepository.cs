using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.DTOs.PROD.user;
using tHerdBackend.Core.Models;

namespace tHerdBackend.Core.Interfaces.Products
{
    public interface IProdProductRepository
    {
        Task<(IEnumerable<ProdProductDto> list, int totalCount)> GetAllAsync(ProductFilterQueryDto query, CancellationToken ct = default);
        Task<(IEnumerable<ProdProductSearchDto> list, int totalCount)> GetAllFrontAsync(ProductFrontFilterQueryDto query, CancellationToken ct = default);
        Task<ProdProductDetailDto?> GetByIdAsync(int id, int? skuId, CancellationToken ct = default);
        Task<int> AddAsync(ProdProductDetailDto product, CancellationToken ct = default);
        Task<bool> UpdateAsync(ProdProductDetailDto product, CancellationToken ct = default);
        Task<bool> DeleteAsync(int id, CancellationToken ct = default);

        Task<IEnumerable<LoadBrandOptionDto>> LoadBrandOptionsAsync(CancellationToken ct = default);
        Task<List<string>> GetDuplicateBarcodesAsync(IEnumerable<string> barcodes, IEnumerable<int> excludeSkuIds);

		Task<List<ProdProductTypeConfigDto>> GetAllProductTypesAsync(CancellationToken ct = default);
		Task<bool> GetByProductNameAsync(string name, int id, CancellationToken ct = default); // 檢查產品名稱是否重複

        Task<List<ProductTypeTreeDto>> GetProductTypeTreeAsync(int? id, CancellationToken ct = default);

        //Task<string> CheckUniqulByBarcodeAsync(List<string> barcodes, CancellationToken ct = default); // 檢查條碼是否重複

        Task<(bool IsLiked, string Message)> ToggleLikeAsync(int userNumberId, int productId, CancellationToken ct = default);

        Task<bool> HasUserLikedProductAsync(int userNumberId, int productId, CancellationToken ct = default);

        Task<ProductStatsDto> GetProductStats(int productId);

        Task<bool> HasUserPurchasedProductAsync(int userNumberId, int productId, CancellationToken ct);

        Task<(bool Success, string Message)> SubmitReviewAsync(int userNumberId, SubmitReviewDto dto, CancellationToken ct);
    }

    // 簡化的查詢模型與分頁結果
}
