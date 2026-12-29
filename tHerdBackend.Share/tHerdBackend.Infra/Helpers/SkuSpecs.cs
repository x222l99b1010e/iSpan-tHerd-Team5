using Microsoft.EntityFrameworkCore;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Helpers
{
	/// <summary>客人看到的規格名稱，例如「30 單位」。商品頁、購物車、訂單與退換貨都用這一份；SpecCode 是內部代碼，不給客人看</summary>
	public static class SkuSpecs
	{
		/// <summary>依規格編號查名稱，選項不只一個時用「 / 」接起來。沒有設定選項的規格是空字串</summary>
		public static async Task<Dictionary<int, string>> SpecNamesAsync(this IQueryable<ProdProductSku> skus, CancellationToken ct = default)
		{
			var rows = await skus.AsNoTracking()
				.Select(s => new
				{
					s.SkuId,
					Names = s.SpecificationOptions
						.OrderBy(o => o.SpecificationConfig.OrderSeq).ThenBy(o => o.SpecificationConfigId)
						.Select(o => o.OptionName).ToList()
				})
				.ToListAsync(ct);
			return rows.ToDictionary(s => s.SkuId, s => string.Join(" / ", s.Names.Where(n => !string.IsNullOrWhiteSpace(n))));
		}
	}
}
