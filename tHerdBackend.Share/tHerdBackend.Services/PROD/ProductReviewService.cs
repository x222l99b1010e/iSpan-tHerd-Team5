using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.PROD
{
	/// <summary>會員寫商品評價：買過而且訂單已完成的才能寫，一個商品一則</summary>
	public class ProductReviewService
	{
		// PROD_ProductReview 的欄位長度
		private const int MaxTitleLength = 100;
		private const int MaxContentLength = 2000;

		private readonly tHerdDBContext _db;

		public ProductReviewService(tHerdDBContext db) => _db = db;

		/// <summary>不能寫評價的原因；可以寫時是 null。按「撰寫評價」與送出時都用這一支</summary>
		public async Task<string?> WhyNotAsync(int productId, int userNumberId, CancellationToken ct = default)
		{
			if (await _db.ProdProductReviews.AnyAsync(r => r.ProductId == productId && r.UserNumberId == userNumberId, ct)) return "您已經評價過這個商品";

			var bought = await _db.OrdOrderItems.AnyAsync(i => i.ProductId == productId
				&& i.Order.UserNumberId == userNumberId && i.Order.OrderStatusId == OrderStatuses.Completed, ct);
			return bought ? null : "買過這個商品、訂單完成之後才能寫評價";
		}

		public Task SubmitAsync(int productId, int userNumberId, SubmitReviewDto form, CancellationToken ct = default)
		{
			var title = form.Title?.Trim() ?? "";
			var content = form.Content?.Trim() ?? "";
			var error = form.Rating is < 1 or > 5 ? "請選 1～5 顆星"
				: title.Length == 0 ? "請填寫標題"
				: title.Length > MaxTitleLength ? $"標題最多 {MaxTitleLength} 字"
				: content.Length == 0 ? "請填寫評價內容"
				: content.Length > MaxContentLength ? $"評價內容最多 {MaxContentLength} 字"
				: null;
			if (error != null) throw new UserFacingException(error);

			return _db.InTransactionAsync(async () =>
			{
				// 鎖住商品，同一個商品的評價一則一則處理，才不會重複送出或把平均分數算錯
				var product = await _db.ProdProducts
					.FromSql($"SELECT * FROM PROD_Product WITH (UPDLOCK, ROWLOCK) WHERE ProductId = {productId}")
					.FirstOrDefaultAsync(ct);
				if (product is not { IsPublished: true }) throw new UserFacingException("商品不存在或已經下架");
				if (await WhyNotAsync(productId, userNumberId, ct) is { } reason) throw new UserFacingException(reason);

				_db.ProdProductReviews.Add(new ProdProductReview
				{
					ProductId = productId,
					UserNumberId = userNumberId,
					Rating = (byte)form.Rating,
					Title = title,
					Content = content,
					CreatedDate = TaiwanTime.Now,
					IsApproved = true
				});
				await _db.SaveChangesAsync(ct);

				var approved = _db.ProdProductReviews.Where(r => r.ProductId == productId && r.IsApproved);
				product.ReviewCount = await approved.CountAsync(ct);
				product.AvgRating = Math.Round(await approved.AverageAsync(r => (decimal)r.Rating, ct), 2, MidpointRounding.AwayFromZero);
				await _db.SaveChangesAsync(ct);
				return true;
			}, ct);
		}
	}
}
