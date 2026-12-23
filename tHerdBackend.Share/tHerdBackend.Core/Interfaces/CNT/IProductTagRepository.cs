using tHerdBackend.Core.DTOs.CNT;

namespace tHerdBackend.Core.Interfaces.CNT
{
	/// <summary>依標籤找商品（文章頁的簡版商品卡片）</summary>
	public interface IProductTagRepository
	{
		Task<IReadOnlyList<ProductBriefDto>> GetProductsByTagIdsAsync(IEnumerable<int> tagIds, int take = 24);
	}
}
