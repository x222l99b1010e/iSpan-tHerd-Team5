using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.ORD;

namespace tHerdBackend.Core.Interfaces.ORD
{
	/// <summary>會員自己的訂單與退換貨申請。查不到或不能做時丟 UserFacingException</summary>
	public interface IMemberOrderService
	{
		Task<PagedResult<MemberOrderRowDto>> GetOrdersAsync(int userNumberId, int page, CancellationToken ct = default);

		Task<MemberOrderDto> GetOrderAsync(int userNumberId, int orderId, CancellationToken ct = default);

		/// <summary>退換貨申請；給 orderId 時只列那一張訂單的</summary>
		Task<PagedResult<MemberReturnDto>> GetReturnsAsync(int userNumberId, int? orderId, int page, CancellationToken ct = default);

		Task<ReturnFormDto> GetReturnFormAsync(int userNumberId, int orderId, CancellationToken ct = default);

		/// <summary>送出退換貨申請，回傳申請單號</summary>
		Task<string> CreateReturnAsync(int userNumberId, ReturnCreateDto dto, CancellationToken ct = default);
	}
}
