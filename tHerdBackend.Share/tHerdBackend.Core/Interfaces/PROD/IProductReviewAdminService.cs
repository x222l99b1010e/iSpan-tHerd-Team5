using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.PROD
{
	/// <summary>後台的商品評價：查詢、隱藏與恢復，不刪資料</summary>
	public interface IProductReviewAdminService
	{
		Task<(int Total, int Filtered, List<ReviewRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(ReviewFilter filter, ListQuery list, CancellationToken ct = default);

		/// <summary>找不到回傳 null</summary>
		Task<ReviewDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default);

		/// <summary>隱藏或恢復評價，並重算這些商品的平均分數與則數。回傳要顯示的訊息</summary>
		Task<string> SetVisibleAsync(IReadOnlyCollection<int> ids, bool visible, int userId, CancellationToken ct = default);
	}
}
