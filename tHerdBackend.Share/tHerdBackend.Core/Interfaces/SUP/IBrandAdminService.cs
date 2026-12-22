using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.SUP
{
	/// <summary>後台品牌管理。不符合規則時丟 UserFacingException，訊息可以直接顯示</summary>
	public interface IBrandAdminService
	{
		Task<(int Total, int Filtered, List<BrandRowDto> Rows)> GetListAsync(BrandFilter filter, ListQuery list, CancellationToken ct = default);
		Task<BrandDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default);
		Task<BrandEditDto?> GetForEditAsync(int id, CancellationToken ct = default);
		Task SaveAsync(BrandEditDto form, int userId, CancellationToken ct = default);
		Task SetActiveAsync(int id, bool isActive, int userId, CancellationToken ct = default);
		Task SetFeaturedAsync(int id, bool isFeatured, int userId, CancellationToken ct = default);

		/// <summary>只有還沒被用過的品牌能刪除，用過的請改停用</summary>
		Task DeleteAsync(int id, CancellationToken ct = default);

		Task<BrandDiscountFormDto?> GetDiscountAsync(int id, CancellationToken ct = default);
		Task SaveDiscountAsync(BrandDiscountEditDto form, int userId, CancellationToken ct = default);

		/// <summary>進行中的折扣結束日改成昨天，還沒跑滿一天的直接取消；回傳處理結果的說明</summary>
		Task<string> EndDiscountAsync(int id, int userId, CancellationToken ct = default);
	}
}
