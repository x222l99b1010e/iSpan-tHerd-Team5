using tHerdBackend.Core.DTOs.SUP.Supplier;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.SUP
{
	/// <summary>後台供應商管理。檢查沒過一律丟 UserFacingException</summary>
	public interface ISupplierService
	{
		Task<(int Total, int Filtered, List<SupplierRowDto> Rows)> GetListAsync(ListQuery list, CancellationToken ct = default);
		Task<List<SupplierOptionDto>> GetOptionsAsync(CancellationToken ct = default);
		Task<SupplierDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default);
		Task<SupplierEditDto?> GetForEditAsync(int id, CancellationToken ct = default);
		Task SaveAsync(SupplierEditDto form, int userId, CancellationToken ct = default);
		Task SetActiveAsync(int id, bool isActive, int userId, CancellationToken ct = default);
		Task DeleteAsync(int id, CancellationToken ct = default);
	}
}
