using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.PROD;

namespace tHerdBackend.Core.Interfaces.CNT
{
	/// <summary>
	/// 給 Controller 用的服務介面：
	/// 輸入 tagId / page / pageSize，回傳商品卡片頁面要顯示的分頁商品資料
	/// </summary>
	public interface ITagProductQueryService
	{
		Task<PagedResult<ProdProductDto>> GetProductsByTagAsync(
			int tagId,
			int page,
			int pageSize,
			string sort   // 新增
		);
	}
}
