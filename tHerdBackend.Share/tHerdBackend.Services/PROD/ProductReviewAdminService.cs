using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.PROD
{
	public class ProductReviewAdminService : IProductReviewAdminService
	{
		private const string NotFound = "找不到這則評價，請重新整理";

		/// <summary>一次最多改一頁的筆數</summary>
		private const int MaxBatch = 100;

		private readonly tHerdDBContext _db;
		private readonly ILogger<ProductReviewAdminService> _logger;

		public ProductReviewAdminService(tHerdDBContext db, ILogger<ProductReviewAdminService> logger)
		{
			_db = db;
			_logger = logger;
		}

		public async Task<(int Total, int Filtered, List<ReviewRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(ReviewFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var reviews = _db.ProdProductReviews.AsNoTracking();
			var total = await reviews.CountAsync(ct);

			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword)) reviews = reviews.Where(r => r.Title.Contains(keyword) || r.Content.Contains(keyword) || r.Product.ProductName.Contains(keyword));
			if (filter.ProductId is { } productId) reviews = reviews.Where(r => r.ProductId == productId);
			if (filter.UserNumberId is { } userNumberId) reviews = reviews.Where(r => r.UserNumberId == userNumberId);
			if (filter.Rating is { } rating) reviews = reviews.Where(r => r.Rating == rating);

			var states = await reviews.GroupBy(r => r.IsApproved).Select(g => new { Visible = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Visible, g => g.Count, ct);
			var (visible, hidden) = (states.GetValueOrDefault(true), states.GetValueOrDefault(false));
			var counts = new Dictionary<string, int> { [ReviewFilter.All] = visible + hidden, [ReviewFilter.Visible] = visible, [ReviewFilter.Hidden] = hidden };
			var current = counts.ContainsKey(filter.Tab ?? "") ? filter.Tab! : ReviewFilter.All;
			if (current != ReviewFilter.All) reviews = reviews.Where(r => r.IsApproved == (current == ReviewFilter.Visible));

			var sorted = list.SortBy switch
			{
				"productName" => reviews.Sort(r => r.Product.ProductName, list.Descending),
				"rating" => reviews.Sort(r => r.Rating, list.Descending),
				_ => reviews.Sort(r => r.CreatedDate, list.SortBy != "createdDate" || list.Descending)
			};
			var rows = await sorted.ThenByDescending(r => r.ReviewId)
				.Skip(list.Start).Take(list.Length)
				.Select(r => new ReviewRowDto
				{
					ReviewId = r.ReviewId,
					ProductId = r.ProductId,
					ProductName = r.Product.ProductName,
					Rating = r.Rating,
					Title = r.Title,
					Content = r.Content,
					UserNumberId = r.UserNumberId,
					UserName = _db.AspNetUsers.Where(u => u.UserNumberId == r.UserNumberId).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
					CreatedDate = r.CreatedDate,
					IsVisible = r.IsApproved
				})
				.ToListAsync(ct);
			return (total, counts[current], rows, counts);
		}

		public Task<ReviewDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default)
			=> _db.ProdProductReviews.AsNoTracking()
				.Where(r => r.ReviewId == id)
				.Select(r => new ReviewDetailsDto
				{
					ReviewId = r.ReviewId,
					ProductId = r.ProductId,
					ProductName = r.Product.ProductName,
					ProductAvgRating = r.Product.AvgRating ?? 0,
					ProductReviewCount = r.Product.ReviewCount ?? 0,
					Rating = r.Rating,
					Title = r.Title,
					Content = r.Content,
					UserNumberId = r.UserNumberId,
					UserName = _db.AspNetUsers.Where(u => u.UserNumberId == r.UserNumberId).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
					CreatedDate = r.CreatedDate,
					RevisedDate = r.RevisedDate,
					IsVisible = r.IsApproved
				})
				.FirstOrDefaultAsync(ct);

		public async Task<string> SetVisibleAsync(IReadOnlyCollection<int> ids, bool visible, int userId, CancellationToken ct = default)
		{
			if (ids.Count == 0) throw new UserFacingException("請先勾選評價");
			if (ids.Count > MaxBatch) throw new UserFacingException($"一次最多處理 {MaxBatch} 則評價");

			var changed = await _db.InTransactionAsync(async () =>
			{
				var productIds = await _db.ProdProductReviews.Where(r => ids.Contains(r.ReviewId)).Select(r => r.ProductId).Distinct().ToListAsync(ct);
				if (productIds.Count == 0) throw new UserFacingException(NotFound);

				var products = await _db.LockForReviewAsync(productIds, ct);
				var changing = await _db.ProdProductReviews.Where(r => ids.Contains(r.ReviewId) && r.IsApproved != visible).Select(r => r.ReviewId).ToListAsync(ct);
				if (changing.Count == 0) return changing;

				var now = TaiwanTime.Now;
				await _db.ProdProductReviews
					.Where(r => changing.Contains(r.ReviewId))
					.ExecuteUpdateAsync(set => set.SetProperty(r => r.IsApproved, visible).SetProperty(r => r.RevisedDate, now), ct);
				await _db.RecalculateRatingAsync(products, ct);
				return changing;
			}, ct);
			if (changed.Count == 0) return $"選的評價原本就是{(visible ? "公開" : "隱藏")}的，沒有改變";

			// 資料表沒有修改人的欄位，誰改的只留在系統紀錄
			_logger.LogInformation("評價 {ReviewIds} 改成{State}，修改人 {UserId}", string.Join(',', changed), visible ? "公開" : "隱藏", userId);
			return visible ? $"已恢復 {changed.Count} 則評價，前台重新顯示" : $"已隱藏 {changed.Count} 則評價，前台不再顯示";
		}
	}
}
