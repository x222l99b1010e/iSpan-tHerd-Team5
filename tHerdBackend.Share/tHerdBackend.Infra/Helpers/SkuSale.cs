using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Helpers
{
	/// <summary>一個規格現在能不能賣、賣多少錢、最多出幾件</summary>
	public class SkuSaleInfo
	{
		public int SkuId { get; set; }
		public int ProductId { get; set; }
		public string ProductName { get; set; } = "";

		/// <summary>內部辨識用的代碼。給客人看的名稱在 SkuSpecs</summary>
		public string? SpecCode { get; set; }

		/// <summary>商品上架、規格啟用、在販售期間內，而且有售價</summary>
		public bool IsOnSale { get; set; }

		public decimal UnitPrice { get; set; }

		/// <summary>商品頁上劃掉的價格</summary>
		public decimal ListPrice { get; set; }

		/// <summary>成交單價：優惠價大於 0 用優惠價，否則用單價；兩者都沒有是 0。還沒算品牌折扣</summary>
		public decimal Price { get; set; }

		/// <summary>可以出貨的件數，不含已過期的批號</summary>
		public int SellableQty { get; set; }

		public decimal WeightGrams { get; set; }
		public int BrandId { get; set; }
		public string BrandName { get; set; } = "";

		/// <summary>進行中的品牌折扣，0.8 是 8 折；沒有折扣是 null</summary>
		public decimal? BrandRate { get; set; }

		/// <summary>買這個數量會遇到的問題；可以買時是 null</summary>
		public string? WhyNot(int qty)
			=> !IsOnSale ? "商品已下架"
				: SellableQty <= 0 ? "已售完"
				: SellableQty < qty ? $"庫存只剩 {SellableQty} 件"
				: null;
	}

	/// <summary>商品清單、加入購物車、購物車頁、試算與結帳都用這一份，條件才不會各寫各的</summary>
	public static class SkuSale
	{
		public const int MaxQtyPerItem = 99;

		/// <summary>算運費用的總重（公斤）</summary>
		public static decimal Kilograms(IEnumerable<(SkuSaleInfo Sku, int Qty)> items) => items.Sum(x => x.Sku.WeightGrams * x.Qty) / 1000m;

		public static IQueryable<SkuSaleInfo> SelectSaleInfo(this IQueryable<ProdProductSku> skus, DateTime now)
		{
			var today = now.Date;
			var day = DateOnly.FromDateTime(now);
			return skus.Select(s => new
			{
				Sku = s,
				s.Product,
				s.Product.Brand,
				InBatches = s.SupStockBatches.Where(b => b.ExpireDate == null || b.ExpireDate >= today).Sum(b => b.Qty)
			}).Select(x => new SkuSaleInfo
			{
				SkuId = x.Sku.SkuId,
				ProductId = x.Sku.ProductId,
				ProductName = x.Product.ProductName,
				SpecCode = x.Sku.SpecCode ?? x.Sku.SkuCode,
				IsOnSale = x.Product.IsPublished && x.Sku.IsActive && x.Sku.StartDate <= now
					&& (x.Sku.EndDate == null || x.Sku.EndDate >= today)
					&& (x.Sku.SalePrice > 0 || x.Sku.UnitPrice > 0),
				UnitPrice = x.Sku.UnitPrice ?? 0,
				ListPrice = x.Sku.ListPrice ?? 0,
				Price = x.Sku.SalePrice > 0 ? x.Sku.SalePrice.Value : x.Sku.UnitPrice > 0 ? x.Sku.UnitPrice.Value : 0,
				SellableQty = x.InBatches < x.Sku.StockQty ? x.InBatches : x.Sku.StockQty,
				WeightGrams = x.Product.Weight ?? 0,
				BrandId = x.Brand.BrandId,
				BrandName = x.Brand.BrandName,
				// 和 BrandDiscount.RunningRate 同一條規則
				BrandRate = x.Brand.IsActive && x.Brand.DiscountRate > 0 && x.Brand.DiscountRate < 1 && x.Brand.StartDate <= day && x.Brand.EndDate >= day
					? x.Brand.DiscountRate : null
			});
		}
	}
}
