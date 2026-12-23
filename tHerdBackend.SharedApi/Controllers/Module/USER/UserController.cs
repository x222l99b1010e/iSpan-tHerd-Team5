using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common;
using tHerdBackend.Services.USER;
using tHerdBackend.SharedApi.Infrastructure;
using tHerdBackend.SharedApi.Infrastructure.Auth;

namespace tHerdBackend.SharedApi.Controllers.Module.USER
{
	/// <summary>登入中的會員：個人資料、密碼、大頭貼、通知與收藏</summary>
	[ApiController]
	[Route("api/user")]
	[Authorize]
	public class UserController : ControllerBase
	{
		private readonly ICurrentUserService _current;
		private readonly tHerdDBContext _herdDb;
		private readonly ISysAssetFileService _fileService;
		private readonly MemberProfileService _profiles;
		private readonly MemberDeletionService _deletion;
		private readonly SignInSession _session;

		/// <summary>前台分頁每頁上限</summary>
		private const int MaxPageSize = 50;

		public UserController(ICurrentUserService current, tHerdDBContext herdDb, ISysAssetFileService fileService,
			MemberProfileService profiles, MemberDeletionService deletion, SignInSession session)
		{
			_current = current;
			_herdDb = herdDb;
			_fileService = fileService;
			_profiles = profiles;
			_deletion = deletion;
			_session = session;
		}

		private static int ClampPageSize(int pageSize, int fallback)
			=> pageSize <= 0 ? fallback : Math.Min(pageSize, MaxPageSize);

		#region 個人資料

		[HttpGet("me/detail")]
		public async Task<ApiResponse<UserDetailDto>> GetMyDetail(CancellationToken ct)
			=> ApiResponse<UserDetailDto>.Ok(await _current.GetRequiredUserDetailAsync(ct));

		[HttpPut("me")]
		public async Task<ApiResponse<object>> UpdateMe([FromBody] MemberProfileDto form)
		{
			await _profiles.SaveAsync(await _current.GetRequiredUserAsync(), form);
			return ApiResponse<object>.Ok(null!, "個人資料已更新");
		}

		/// <summary>改完密碼其他裝置都要重新登入，這個瀏覽器換上回傳的新憑證</summary>
		[HttpPost("change-password")]
		[EnableRateLimiting(RateLimits.SignIn)]
		public async Task<ApiResponse<SignInDto>> ChangePassword([FromBody] ChangePasswordDto form)
		{
			var user = await _current.GetRequiredUserAsync();
			await _profiles.ChangePasswordAsync(user, form.OldPassword, form.NewPassword);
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

		/// <summary>
		/// 依會員等級代碼取得等級資料
		/// 來源：USER_MemberRank (tHerdDBContext)
		/// </summary>
		[HttpGet("member-ranks/{id}")]
		public async Task<IActionResult> GetMemberRank([FromRoute] string id)
		{
			if (string.IsNullOrWhiteSpace(id))
				return BadRequest(new { error = "缺少等級代碼" });

			var rank = await _herdDb.UserMemberRanks
				.AsNoTracking()
				.Where(r => r.MemberRankId == id)
				.Select(r => new MemberRankDto
				{
					MemberRankId = r.MemberRankId,
					RankName = r.RankName,
					TotalSpentForUpgrade = r.TotalSpentForUpgrade,
					OrderCountForUpgrade = r.OrderCountForUpgrade,
					RebateRate = r.RebateRate,
					RankDescription = r.RankDescription,
					IsActive = r.IsActive
				})
				.FirstOrDefaultAsync();

			if (rank == null)
				return NotFound(new { error = "找不到會員等級" });

			return Ok(rank);
		}

		/// <summary>
		/// 目前登入者的「通知偏好」清單
		/// 來源：USER_Notification (tHerdDBContext) by UserNumberId
		/// </summary>
		[HttpGet("notifications")]
		public async Task<IActionResult> GetMyNotifications()
		{
			try
			{
				var numberId = _current.GetRequiredUserNumberId();

				var list = await _herdDb.UserNotifications
					.AsNoTracking()
					.Where(n => n.UserNumberId == numberId)
					.OrderByDescending(n => n.CreatedDate)
					.Select(n => new NotificationDto
					{
						NotificationId = n.NotificationId,
						NotificationType = n.NotificationType,
						IsActive = n.IsActive,
						CreatedDate = n.CreatedDate,
						RevisedDate = n.RevisedDate
					})
					.ToListAsync();

				return Ok(list);
			}
			catch (UnauthorizedAccessException)
			{
				return Unauthorized(new { error = "未登入" });
			}
			catch (KeyNotFoundException ex)
			{
				return NotFound(new { error = ex.Message });
			}
		}

		// =========================
		// =  NotificationHistory  =
		// =========================

		/// <summary>
		/// 未讀通知數（給側邊欄 badge）
		/// 來源：USER_NotificationHistory
		/// </summary>
		[HttpGet("notifications/unread-count")]
		public async Task<IActionResult> GetUnreadCount()
		{
			try
			{
				var numberId = _current.GetRequiredUserNumberId();

				var count = await _herdDb.UserNotificationHistories
					.AsNoTracking()
					.Where(n => n.UserNumberId == numberId && !n.IsRead)
					.CountAsync();

				return Ok(new { count });
			}
			catch (UnauthorizedAccessException)
			{
				return Unauthorized(new { error = "未登入" });
			}
			catch (KeyNotFoundException ex)
			{
				return NotFound(new { error = ex.Message });
			}
		}

		/// <summary>
		/// 通知清單（預設只取未讀，可用 onlyUnread=false 取全部），含分頁
		/// GET /api/user/notifications/history?onlyUnread=true&page=1&pageSize=20
		/// </summary>
		[HttpGet("notifications/history")]
		public async Task<IActionResult> GetNotificationHistory(
			[FromQuery] bool onlyUnread = true,
			[FromQuery] int page = 1,
			[FromQuery] int pageSize = 20)
		{
			try
			{
				var numberId = _current.GetRequiredUserNumberId();
				page = page <= 0 ? 1 : page;
				pageSize = ClampPageSize(pageSize, 20);

				var q = _herdDb.UserNotificationHistories.AsNoTracking()
					.Where(n => n.UserNumberId == numberId);

				if (onlyUnread) q = q.Where(n => !n.IsRead);

				var total = await q.CountAsync();

				var items = await q
					.OrderByDescending(n => n.SentDate)
					.Skip((page - 1) * pageSize)
					.Take(pageSize)
					.Select(n => new NotificationItemDto(
						n.NotificationHistoryId,
						n.NotificationType,
						n.ContentTitle,
						n.Content,
						n.DeliveryChannel,
						n.SentDate,
						n.Status,
						n.ModuleId,
						n.IsRead
					))
					.ToListAsync();

				return Ok(new PagedResult<NotificationItemDto>(items, total, page, pageSize));
			}
			catch (UnauthorizedAccessException)
			{
				return Unauthorized(new { error = "未登入" });
			}
			catch (KeyNotFoundException ex)
			{
				return NotFound(new { error = ex.Message });
			}
		}

		/// <summary>
		/// 標記單筆通知為已讀
		/// POST /api/user/notifications/{id}/read
		/// </summary>
		[HttpPost("notifications/{id}/read")]
		public async Task<IActionResult> MarkNotificationRead([FromRoute] int id)
		{
			try
			{
				var numberId = _current.GetRequiredUserNumberId();

				var row = await _herdDb.UserNotificationHistories
					.Where(n => n.NotificationHistoryId == id && n.UserNumberId == numberId)
					.FirstOrDefaultAsync();

				if (row == null) return NotFound();

				if (!row.IsRead)
				{
					row.IsRead = true;
					await _herdDb.SaveChangesAsync();
				}
				return Ok(new { ok = true });
			}
			catch (UnauthorizedAccessException)
			{
				return Unauthorized(new { error = "未登入" });
			}
			catch (KeyNotFoundException ex)
			{
				return NotFound(new { error = ex.Message });
			}
		}

		/// <summary>
		/// 將目前使用者所有未讀通知標記為已讀（可選：最近 N 天）
		/// POST /api/user/notifications/read-all?days=30
		/// </summary>
		[HttpPost("notifications/read-all")]
		public async Task<IActionResult> MarkAllNotificationsRead([FromQuery] int? days = null)
		{
			try
			{
				var numberId = _current.GetRequiredUserNumberId();

				var q = _herdDb.UserNotificationHistories
					.Where(n => n.UserNumberId == numberId && !n.IsRead);

				if (days is int d && d > 0)
				{
					var since = DateTime.UtcNow.AddDays(-d);
					q = q.Where(n => n.SentDate >= since);
				}

#if NET7_0_OR_GREATER
				var affected = await q.ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
#else
                var list = await q.ToListAsync();
                foreach (var n in list) n.IsRead = true;
                var affected = await _herdDb.SaveChangesAsync();
#endif
				return Ok(new { ok = true, affected });
			}
			catch (UnauthorizedAccessException)
			{
				return Unauthorized(new { error = "未登入" });
			}
			catch (KeyNotFoundException ex)
			{
				return NotFound(new { error = ex.Message });
			}
		}

		// ======== Wishlist / Favorites for current user ========

		public record FavoriteDto(int ProductId);

		/// <summary>加入願望清單（冪等） POST /api/user/favorites</summary>
		[HttpPost("favorites")]
		public async Task<IActionResult> AddFavorite([FromBody] FavoriteDto dto)
		{
			if (dto is null || dto.ProductId <= 0)
				return BadRequest(new { error = "無效的 ProductId" });

			try
			{
				var numberId = _current.GetRequiredUserNumberId();

				// 可選：確認商品存在且已發佈
				var prodExists = await _herdDb.ProdProducts
					.AsNoTracking()
					.AnyAsync(p => p.ProductId == dto.ProductId && p.IsPublished);
				if (!prodExists)
					return NotFound(new { error = "商品不存在或未上架" });

				// 已存在 → 冪等成功
				var existed = await _herdDb.ProdProductFavorites.FindAsync(dto.ProductId, numberId);
				if (existed != null)
					return Ok(new { ok = true, isFavorited = true });

				_herdDb.ProdProductFavorites.Add(new ProdProductFavorite
				{
					ProductId = dto.ProductId,
					UserNumberId = numberId,
					CreatedDate = DateTime.UtcNow
				});

				try
				{
					await _herdDb.SaveChangesAsync();
					return Ok(new { ok = true, isFavorited = true });
				}
				catch (DbUpdateException)
				{
					// 競態下複合鍵衝突 → 視為成功
					return Ok(new { ok = true, isFavorited = true });
				}
			}
			catch (UnauthorizedAccessException)
			{
				return Unauthorized(new { error = "未登入" });
			}
			catch (KeyNotFoundException ex)
			{
				return NotFound(new { error = ex.Message });
			}
		}

		/// <summary>移除願望清單（冪等） DELETE /api/user/favorites/{productId}</summary>
		[HttpDelete("favorites/{productId:int}")]
		public async Task<IActionResult> RemoveFavorite([FromRoute] int productId)
		{
			if (productId <= 0) return BadRequest(new { error = "無效的 ProductId" });

			try
			{
				var numberId = _current.GetRequiredUserNumberId();

				var row = await _herdDb.ProdProductFavorites.FindAsync(productId, numberId);
				if (row == null)
					return Ok(new { ok = true, isFavorited = false });

				_herdDb.ProdProductFavorites.Remove(row);
				await _herdDb.SaveChangesAsync();

				return Ok(new { ok = true, isFavorited = false });
			}
			catch (UnauthorizedAccessException)
			{
				return Unauthorized(new { error = "未登入" });
			}
			catch (KeyNotFoundException ex)
			{
				return NotFound(new { error = ex.Message });
			}
		}

		/// <summary>切換願望清單（加入/移除） POST /api/user/favorites/toggle</summary>
		[HttpPost("favorites/toggle")]
		public async Task<IActionResult> ToggleFavorite([FromBody] FavoriteDto dto)
		{
			if (dto is null || dto.ProductId <= 0)
				return BadRequest(new { error = "無效的 ProductId" });

			try
			{
				var numberId = _current.GetRequiredUserNumberId();

				var row = await _herdDb.ProdProductFavorites.FindAsync(dto.ProductId, numberId);
				if (row == null)
				{
					// 可選：確認商品存在且已發佈
					var prodExists = await _herdDb.ProdProducts
						.AsNoTracking()
						.AnyAsync(p => p.ProductId == dto.ProductId && p.IsPublished);
					if (!prodExists)
						return NotFound(new { error = "商品不存在或未上架" });

					_herdDb.ProdProductFavorites.Add(new ProdProductFavorite
					{
						ProductId = dto.ProductId,
						UserNumberId = numberId,
						CreatedDate = DateTime.UtcNow
					});

					try
					{
						await _herdDb.SaveChangesAsync();
					}
					catch (DbUpdateException)
					{
						// 同時送出兩次時，另一個請求已經加入，視為成功
					}
					return Ok(new { ok = true, isFavorited = true });
				}
				else
				{
					_herdDb.ProdProductFavorites.Remove(row);
					await _herdDb.SaveChangesAsync();
					return Ok(new { ok = true, isFavorited = false });
				}
			}
			catch (UnauthorizedAccessException)
			{
				return Unauthorized(new { error = "未登入" });
			}
			catch (KeyNotFoundException ex)
			{
				return NotFound(new { error = ex.Message });
			}
		}

		/// <summary>我的願望清單（分頁，含商品摘要） GET /api/user/favorites?page=1&pageSize=10</summary>
		[HttpGet("favorites")]
		public async Task<IActionResult> GetFavorites([FromQuery] int page = 1, [FromQuery] int pageSize = 10)
		{
			try
			{
				var numberId = _current.GetRequiredUserNumberId();
				page = page <= 0 ? 1 : page;
				pageSize = ClampPageSize(pageSize, 10);

				var q = from f in _herdDb.ProdProductFavorites.AsNoTracking()
						join p in _herdDb.ProdProducts.AsNoTracking()
							on f.ProductId equals p.ProductId
						where f.UserNumberId == numberId
						orderby f.CreatedDate descending
						select new
						{
							productId = p.ProductId,
							productName = p.ProductName,
							badge = p.Badge,
							isPublished = p.IsPublished,
							createdDate = f.CreatedDate
							// 若需要主圖/價格，可在此再 join 你的圖片/價格表或視圖
						};

				var total = await q.CountAsync();
				var items = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

				return Ok(new { items, total, page, pageSize });
			}
			catch (UnauthorizedAccessException)
			{
				return Unauthorized(new { error = "未登入" });
			}
			catch (KeyNotFoundException ex)
			{
				return NotFound(new { error = ex.Message });
			}
		}


		/// <summary>我的願望清單數量（側欄 badge） GET /api/user/favorites/count</summary>
		[HttpGet("favorites/count")]
		public async Task<IActionResult> GetFavoriteCount()
		{
			try
			{
				var numberId = _current.GetRequiredUserNumberId();

				var count = await _herdDb.ProdProductFavorites
					.AsNoTracking()
					.Where(f => f.UserNumberId == numberId)
					.CountAsync();

				return Ok(new { count });
			}
			catch (UnauthorizedAccessException)
			{
				return Unauthorized(new { error = "未登入" });
			}
			catch (KeyNotFoundException ex)
			{
				return NotFound(new { error = ex.Message });
			}
		}

		/// <summary>我的願望清單 ProductId 清單（給商品頁快速畫心） GET /api/user/favorites/ids</summary>
		[HttpGet("favorites/ids")]
		public async Task<IActionResult> GetFavoriteIds()
		{
			try
			{
				var numberId = _current.GetRequiredUserNumberId();

				var ids = await _herdDb.ProdProductFavorites
					.AsNoTracking()
					.Where(f => f.UserNumberId == numberId)
					.Select(f => f.ProductId)
					.ToListAsync();

				return Ok(ids);
			}
			catch (UnauthorizedAccessException)
			{
				return Unauthorized(new { error = "未登入" });
			}
			catch (KeyNotFoundException ex)
			{
				return NotFound(new { error = ex.Message });
			}
		}
	}
}
