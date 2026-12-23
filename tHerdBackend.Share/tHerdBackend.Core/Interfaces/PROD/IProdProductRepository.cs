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

        Task<List<ProductTypeTreeDto>> GetProductTypeTreeAsync(int? id, CancellationToken ct = default);

        Task<(bool IsLiked, string Message)> ToggleLikeAsync(int userNumberId, int productId, CancellationToken ct = default);

        Task<bool> HasUserLikedProductAsync(int userNumberId, int productId, CancellationToken ct = default);

        Task<ProductStatsDto> GetProductStats(int productId);

        Task<bool> HasUserPurchasedProductAsync(int userNumberId, int productId, CancellationToken ct);

        Task<(bool Success, string Message)> SubmitReviewAsync(int userNumberId, SubmitReviewDto dto, CancellationToken ct);
    }
}
