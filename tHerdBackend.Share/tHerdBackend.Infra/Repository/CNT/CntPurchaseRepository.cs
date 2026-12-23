using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Repository.CNT
{
	public class CntPurchaseRepository : ICntPurchaseRepository
	{
		/// <summary>會員中心「我買過的文章」最多回傳的筆數</summary>
		private const int MaxPurchasedList = 200;

		private readonly tHerdDBContext _db;

		public CntPurchaseRepository(tHerdDBContext db)
		{
			_db = db;
		}

		// 1️⃣ 取得某會員 + 某文章的最新購買摘要（或 null）
		public async Task<PurchaseSummaryDto?> GetByUserAndPageAsync(
			int userNumberId,
			int pageId,
			CancellationToken ct = default)
		{
			var entity = await _db.CntPurchases
								  .AsNoTracking()
								  .Where(x => x.UserNumberId == userNumberId &&
											  x.PageId == pageId)
								  .OrderByDescending(x => x.CreatedDate)
								  .ThenByDescending(x => x.PurchaseId)
								  .FirstOrDefaultAsync(ct);

			return entity == null ? null : MapToSummary(entity);
		}

		// 1-1 取得單筆購買紀錄（付款確認用，含交易編號與會員編號）
		public async Task<CntPurchaseRecord?> GetRecordAsync(
			int purchaseId,
			CancellationToken ct = default)
		{
			return await _db.CntPurchases
							.AsNoTracking()
							.Where(x => x.PurchaseId == purchaseId)
							.Select(x => new CntPurchaseRecord
							{
								PurchaseId = x.PurchaseId,
								UserNumberId = x.UserNumberId,
								PageId = x.PageId,
								Amount = x.UnitPrice,
								IsPaid = x.IsPaid,
								PaymentMethod = x.PaymentMethod,
								PaymentStatus = x.PaymentStatus,
								GatewayTransactionId = x.GatewayTransactionId
							})
							.FirstOrDefaultAsync(ct);
		}

		// 2️⃣ 建立一筆新的購買紀錄（PENDING），回傳摘要
		public async Task<PurchaseSummaryDto> CreateAsync(
			int userNumberId,
			int pageId,
			decimal unitPrice,
			string paymentMethod,
			CancellationToken ct = default)
		{
			var entity = new CntPurchase
			{
				UserNumberId = userNumberId,
				PageId = pageId,
				UnitPrice = unitPrice,
				IsPaid = false,
				PaymentMethod = paymentMethod,
				PaymentStatus = "PENDING",
				Currency = "TWD",
				CreatedDate = DateTime.Now
			};

			await _db.CntPurchases.AddAsync(entity, ct);
			await _db.SaveChangesAsync(ct);

			return MapToSummary(entity);
		}

		// 3️⃣ 更新付款狀態（例如金流 callback 後）。已付款的紀錄不再改動。
		public async Task<bool> UpdatePaymentAsync(
			int purchaseId,
			bool isPaid,
			string paymentStatus,
			string? gatewayTransactionId,
			CancellationToken ct = default)
		{
			var entity = await _db.CntPurchases
								  .FirstOrDefaultAsync(x => x.PurchaseId == purchaseId, ct);

			if (entity == null) return false;
			if (entity.IsPaid) return false;

			entity.IsPaid = isPaid;
			entity.PaymentStatus = paymentStatus;
			entity.GatewayTransactionId = gatewayTransactionId;
			entity.RevisedDate = DateTime.Now;

			await _db.SaveChangesAsync(ct);
			return true;
		}

		// 4️⃣ 會員中心：取得某會員所有已付款的文章清單（直接投影，最多 MaxPurchasedList 筆）
		public async Task<IReadOnlyList<PurchasedArticleDto>> GetPaidByUserAsync(
			int userNumberId,
			CancellationToken ct = default)
		{
			return await _db.CntPurchases
							.AsNoTracking()
							.Where(x => x.UserNumberId == userNumberId && x.IsPaid && x.Page != null)
							.OrderByDescending(x => x.CreatedDate)
							.ThenByDescending(x => x.PurchaseId)
							.Take(MaxPurchasedList)
							.Select(x => new PurchasedArticleDto
							{
								PurchaseId = x.PurchaseId,
								PageId = x.PageId,
								Title = x.Page.Title,
								UnitPrice = x.UnitPrice,
								PurchasedDate = x.CreatedDate,
								PublishedDate = x.Page.PublishedDate,
								CategoryName = x.Page.PageType.TypeName ?? ""
							})
							.ToListAsync(ct);
		}

		// 共用：把 Entity 變成 PurchaseSummaryDto
		private static PurchaseSummaryDto MapToSummary(CntPurchase x)
		{
			return new PurchaseSummaryDto
			{
				PurchaseId = x.PurchaseId,
				PageId = x.PageId,
				Amount = x.UnitPrice,
				IsPaid = x.IsPaid,
				PaymentMethod = x.PaymentMethod,
				PaymentStatus = x.PaymentStatus,
				PaymentUrl = null   // 付款網址由 Service 向金流要到之後補上
			};
		}
	}
}
