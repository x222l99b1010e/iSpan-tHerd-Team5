using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.PROD;
using tHerdBackend.Services.USER;
using tHerdBackend.SharedApi.Infrastructure;
using tHerdBackend.SharedApi.Infrastructure.Auth;

namespace tHerdBackend.SharedApi.Controllers.Module.USER
{
	/// <summary>登入中的會員：個人資料、密碼、大頭貼、等級與收藏</summary>
	[ApiController]
	[Route("api/user")]
	[Authorize]
	public class UserController : ControllerBase
	{
		private readonly ICurrentUserService _current;
		private readonly ISysAssetFileService _fileService;
		private readonly MemberProfileService _profiles;
		private readonly MemberDeletionService _deletion;
		private readonly SignInSession _session;

		public UserController(ICurrentUserService current, ISysAssetFileService fileService,
			MemberProfileService profiles, MemberDeletionService deletion, SignInSession session)
		{
			_current = current;
			_fileService = fileService;
			_profiles = profiles;
			_deletion = deletion;
			_session = session;
		}

		#region 個人資料

		[HttpGet("me/detail")]
		public async Task<ApiResponse<UserDetailDto>> GetMyDetail(CancellationToken ct)
			=> ApiResponse<UserDetailDto>.Ok(await _current.GetRequiredUserDetailAsync(ct));

		/// <summary>回傳新的版本，同一頁再存一次時要送回來</summary>
		[HttpPut("me")]
		public async Task<ApiResponse<string>> UpdateMe([FromBody] MemberProfileDto form)
			=> ApiResponse<string>.Ok(await _profiles.SaveAsync(await _current.GetRequiredUserAsync(), form), "個人資料已更新");

		/// <summary>改完密碼其他裝置都要重新登入，這個瀏覽器換上回傳的新憑證</summary>
		[HttpPost("change-password")]
		[EnableRateLimiting(RateLimits.SignIn)]
		public async Task<ApiResponse<SignInDto>> ChangePassword([FromServices] OwnPassword password, [FromBody] ChangePasswordDto form)
		{
			var user = await _current.GetRequiredUserAsync();
			await password.ChangeAsync(user, form.OldPassword, form.NewPassword);
			return ApiResponse<SignInDto>.Ok(await _session.RestartAsync(user, "password changed"), "密碼已變更，其他裝置需要重新登入");
		}

		/// <summary>刪除帳戶：停用並清掉個人資料，不能復原</summary>
		[HttpPost("me/delete")]
		[EnableRateLimiting(RateLimits.SignIn)]
		public async Task<ApiResponse<object>> DeleteMe([FromServices] AccountStatusCheck status, [FromBody] DeleteAccountDto form, CancellationToken ct)
		{
			var user = await _current.GetRequiredUserAsync(ct);
			await _deletion.DeleteAsync(user, form, ct);
			status.Forget(user.Id);
			await _session.EndAsync();
			return ApiResponse<object>.Ok(null!, "帳戶已刪除");
		}

		#endregion

		#region 大頭貼

		/// <summary>沒有大頭貼時 data 是 null</summary>
		[HttpGet("avatar")]
		public async Task<ApiResponse<UploadedAsset?>> GetAvatar(CancellationToken ct)
		{
			var user = await _current.GetRequiredUserAsync(ct);
			var file = user.ImgId is > 0 ? await _fileService.GetFileById(user.ImgId.Value, ct) : null;
			return ApiResponse<UploadedAsset?>.Ok(file == null ? null : new UploadedAsset(file.FileId, file.FileUrl));
		}

		[HttpPost("avatar")]
		[Consumes("multipart/form-data")]
		[RequestSizeLimit(6_000_000)]
		[EnableRateLimiting(RateLimits.Submit)]
		public async Task<ApiResponse<UploadedAsset>> UploadAvatar(IFormFile? file, CancellationToken ct)
			=> ApiResponse<UploadedAsset>.Ok(await _profiles.ChangeAvatarAsync(await _current.GetRequiredUserAsync(ct), file, ct), "大頭貼已更新");

		[HttpDelete("avatar")]
		public async Task<ApiResponse<object>> DeleteAvatar()
		{
			await _profiles.RemoveAvatarAsync(await _current.GetRequiredUserAsync());
			return ApiResponse<object>.Ok(null!, "大頭貼已移除");
		}

		#endregion

		/// <summary>我的等級、有效期限與今年的消費，以及各等級的門檻與限定優惠券</summary>
		[HttpGet("rank")]
		public async Task<ApiResponse<MyRankDto>> GetMyRank([FromServices] MemberRankService ranks, [FromServices] IMktCouponService coupons, CancellationToken ct)
		{
			var rank = await ranks.GetMineAsync(_current.GetRequiredUserNumberId(), ct);
			rank.Offers = await coupons.GetRankOffersAsync(ct);
			return ApiResponse<MyRankDto>.Ok(rank);
		}

		/// <summary>我的收藏，最近收藏的在前面。加入與取消見 <c>PUT /api/prod/products/{id}/favorite</c></summary>
		[HttpGet("favorites")]
		public async Task<ApiResponse<PagedResult<ProductCardDto>>> GetFavorites([FromServices] ProductCatalogService catalog,
			[FromQuery] string? keyword, [FromQuery] int page = 1, [FromQuery] int pageSize = 12, CancellationToken ct = default)
		{
			var query = new ProductSearchDto { Keyword = keyword, PageIndex = page, PageSize = pageSize };
			return ApiResponse<PagedResult<ProductCardDto>>.Ok(
				await catalog.SearchAsync(query, new ProductScope(FavoriteUserNumberId: _current.GetRequiredUserNumberId()), ct));
		}
	}
}
