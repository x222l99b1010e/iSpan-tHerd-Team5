using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;                // ← 這行一定要有，為了 ToListAsync
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Repository.CNT
{
	public class ProductBriefRepository : IProductTagRepository
	{
		/// <summary>一次最多回傳的商品數</summary>
		private const int MaxTake = 60;

		private readonly tHerdDBContext _db;

		public ProductBriefRepository(tHerdDBContext db)
		{
			_db = db;
		}

		public async Task<IReadOnlyList<ProductBriefDto>> GetProductsByTagIdsAsync(
			IEnumerable<int> tagIds,
			int take = 24)
		{
			// 1. 整理傳進來的 tag 清單
			var tagIdList = tagIds
				.Distinct()
				.ToList();

			if (!tagIdList.Any())
				return new List<ProductBriefDto>();

			if (take < 1 || take > MaxTake) take = 24;

			// 2. 同一個商品掛了好幾個標籤時只算一次：
			//    依商品分組，主要標籤優先、後台手動排序小的優先、最近修改的優先
			var picked = await (
				from pt in _db.CntProductTags
				where tagIdList.Contains(pt.TagId)
					  && pt.IsVisible == true
					  && pt.IsDeleted == false
					  && pt.Product.IsPublished == true
				group pt by pt.ProductId into g
				select new
				{
					ProductId = g.Key,
					Primary = g.Max(x => x.IsPrimary ? 1 : 0),
					Order = g.Min(x => x.DisplayOrder),
					Latest = g.Max(x => x.Product.RevisedDate ?? x.Product.CreatedDate)
				})
				.OrderByDescending(x => x.Primary)
				.ThenBy(x => x.Order)
				.ThenByDescending(x => x.Latest)
				.ThenBy(x => x.ProductId)
				.Take(take)
				.ToListAsync();

			if (picked.Count == 0)
				return new List<ProductBriefDto>();

			// 3. 取商品基本資料，再照上面排好的順序回傳
			var ids = picked.Select(x => x.ProductId).ToList();
			var products = await _db.ProdProducts
				.AsNoTracking()
				.Where(p => ids.Contains(p.ProductId))
				.Select(p => new ProductBriefDto
				{
					ProductId = p.ProductId,
					ProductName = p.ProductName,
					ShortDesc = p.ShortDesc,
					Badge = p.Badge,
					MainSkuId = p.MainSkuId
				})
				.ToListAsync();

			var byId = products.ToDictionary(p => p.ProductId);
			return ids.Where(byId.ContainsKey).Select(id => byId[id]).ToList();
		}
	}
}
