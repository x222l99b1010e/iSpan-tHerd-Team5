using tHerdBackend.Core.DTOs.USER;

namespace tHerdBackend.Core.Interfaces.USER
{
	/// <summary>前台 API 目前登入的會員</summary>
	public interface ICurrentUserService
	{
		/// <summary>會員編號；沒有登入是 null</summary>
		int? TryGetUserNumberId();

		/// <summary>會員編號；沒有登入回 401</summary>
		int GetRequiredUserNumberId();

		/// <summary>帳號資料，可以直接修改後存檔</summary>
		Task<ApplicationUser> GetRequiredUserAsync(CancellationToken ct = default);

		/// <summary>給畫面看的會員資料</summary>
		Task<UserDetailDto> GetRequiredUserDetailAsync(CancellationToken ct = default);
	}
}
