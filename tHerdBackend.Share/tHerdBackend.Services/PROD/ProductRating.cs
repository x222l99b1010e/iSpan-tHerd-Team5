using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.PROD
{
	/// <summary>
	/// 存在商品上的平均分數與評價則數，只算公開中的評價。
	/// 改評價時在同一個交易裡先鎖商品、改評價、再重算，兩個人同時改同一個商品才不會算錯
	/// </summary>
	public static class ProductRating
	{
		public static Task<List<ProdProduct>> LockForReviewAsync(this tHerdDBContext db, IReadOnlyCollection<int> productIds, CancellationToken ct = default)
			=> db.ProdProducts
				.FromSqlRaw("SELECT * FROM PROD_Product WITH (UPDLOCK, ROWLOCK) WHERE ProductId IN (SELECT CAST([value] AS int) FROM OPENJSON({0}))", JsonSerializer.Serialize(productIds))
				.OrderBy(p => p.ProductId)
				.ToListAsync(ct);

		/// <param name="products"><see cref="LockForReviewAsync"/> 鎖住的商品</param>
		public static async Task RecalculateRatingAsync(this tHerdDBContext db, List<ProdProduct> products, CancellationToken ct = default)
		{
			var ids = products.Select(p => p.ProductId).ToList();
			var ratings = await db.ProdProductReviews
				.Where(r => r.IsApproved && ids.Contains(r.ProductId))
				.GroupBy(r => r.ProductId)
				.Select(g => new { ProductId = g.Key, Count = g.Count(), Average = g.Average(r => (decimal)r.Rating) })
				.ToDictionaryAsync(g => g.ProductId, ct);

			foreach (var product in products)
			{
				var rating = ratings.GetValueOrDefault(product.ProductId);
				product.ReviewCount = rating?.Count ?? 0;
				product.AvgRating = Math.Round(rating?.Average ?? 0, 2, MidpointRounding.AwayFromZero);
			}
			await db.SaveChangesAsync(ct);
		}
	}
}
