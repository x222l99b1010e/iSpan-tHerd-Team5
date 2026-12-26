using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.ORD
{
	/// <summary>後台的退換貨審核：待審核／審核中 → 退款中、補寄中或駁回 → 結案</summary>
	public interface IReturnAdminService
	{
		/// <summary>Counts 是每個狀態分頁的筆數，跟著關鍵字與類型一起變</summary>
		Task<(int Total, int Filtered, List<ReturnRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(ReturnFilter filter, ListQuery list, CancellationToken ct = default);

		Task<ReturnDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default);

		/// <summary>核准或駁回，核准補寄時扣掉補寄的庫存；Errors 是欄位錯誤，有錯誤時不會存檔</summary>
		Task<(string Message, List<FieldError> Errors)> ReviewAsync(ReturnReviewDto form, int userId, CancellationToken ct = default);

		/// <summary>款項已退或商品已補寄，結束這張申請；退回的商品可以再賣的加回庫存。Errors 是欄位錯誤，有錯誤時不會存檔</summary>
		Task<(string Message, List<FieldError> Errors)> CompleteAsync(ReturnCompleteDto form, int userId, CancellationToken ct = default);
	}
}
