using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.PROD
{
	/// <summary>會員對商品的收藏與按讚</summary>
	public class ProductReactionService
	{
		private readonly tHerdDBContext _db;

		public ProductReactionService(tHerdDBContext db) => _db = db;

		/// <summary>沒有這個商品時是 null</summary>
		public Task<ProductReactionsDto?> GetAsync(int productId, int? userNumberId, CancellationToken ct = default)
			=> _db.ProdProducts.AsNoTracking()
				.Where(p => p.ProductId == productId)
				.Select(p => new ProductReactionsDto
				{
					FavoriteCount = p.ProdProductFavorites.Count,
					LikeCount = p.ProdProductLikes.Count,
					IsFavorited = p.ProdProductFavorites.Any(f => f.UserNumberId == userNumberId),
					IsLiked = p.ProdProductLikes.Any(l => l.UserNumberId == userNumberId)
				})
				.FirstOrDefaultAsync(ct);

		public async Task SetFavoriteAsync(int productId, int userNumberId, bool on, CancellationToken ct = default)
		{
			var mine = _db.ProdProductFavorites.Where(f => f.ProductId == productId && f.UserNumberId == userNumberId);
			if (!on) await mine.ExecuteDeleteAsync(ct);
			else if (!await mine.AnyAsync(ct))
				await AddAsync(productId, new ProdProductFavorite { ProductId = productId, UserNumberId = userNumberId, CreatedDate = TaiwanTime.Now }, ct);
		}

		public async Task SetLikeAsync(int productId, int userNumberId, bool on, CancellationToken ct = default)
		{
			var mine = _db.ProdProductLikes.Where(l => l.ProductId == productId && l.UserNumberId == userNumberId);
			if (!on) await mine.ExecuteDeleteAsync(ct);
			else if (!await mine.AnyAsync(ct))
				await AddAsync(productId, new ProdProductLike { ProductId = productId, UserNumberId = userNumberId, CreatedDate = TaiwanTime.Now }, ct);
		}

		/// <summary>下架的商品不能再收藏或按讚，但已經收藏的可以取消</summary>
		private async Task AddAsync(int productId, object row, CancellationToken ct)
		{
			if (!await _db.ProdProducts.AnyAsync(p => p.ProductId == productId && p.IsPublished, ct)) throw new UserFacingException("商品不存在或已經下架");

			_db.Add(row);
			try
			{
				await _db.SaveChangesAsync(ct);
			}
			catch (DbUpdateException ex) when (SqlErrors.IsDuplicate(ex))
			{
				// 同一個人同時送出兩次，另一個請求已經加好
				_db.ChangeTracker.Clear();
			}
		}
	}
}
