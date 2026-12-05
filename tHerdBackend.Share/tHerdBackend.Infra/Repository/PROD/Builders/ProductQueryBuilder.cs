using System.Text;
using tHerdBackend.Core.DTOs.PROD;

namespace tHerdBackend.Infra.Repository.PROD.Builders
{
	/// <summary>
	/// 組 SQL 條件、排序、分頁
	/// </summary>
	public static class ProductQueryBuilder
	{
		public static void AppendFilters(StringBuilder sql, ProductFilterQueryDto query)
		{
			if (query.ProductId.HasValue)
				sql.Append(" AND p.ProductId = @ProductId");
			if (!string.IsNullOrWhiteSpace(query.Keyword))
				sql.Append(" AND p.ProductName LIKE CONCAT('%', @Keyword, '%')");
			if (query.BrandId.HasValue)
				sql.Append(" AND p.BrandId = @BrandId");
			if (query.ProductTypeId.HasValue)
				sql.Append(" AND EXISTS (SELECT 1 FROM PROD_ProductType tf WHERE tf.ProductId = p.ProductId AND tf.ProductTypeId = @ProductTypeId)");
			if (query.MinPrice.HasValue)
				sql.Append(" AND sp.MinSkuPrice >= @MinPrice");
			if (query.MaxPrice.HasValue)
				sql.Append(" AND sp.MaxSkuPrice <= @MaxPrice");
			if (query.IsPublished.HasValue)
				sql.Append(" AND p.IsPublished = @IsPublished");
		}

		/// <summary>
		/// 排序欄位白名單（SortBy 只接受這些值，不會直接拼進 SQL）。
		/// 後台商品列表點表頭排序時會傳這些 key；最後一律補 ProductId，
		/// 讓同一商品的多筆分類列排在一起，翻頁也不會跳動。
		/// </summary>
		public static string BuildOrderClause(ProductFilterQueryDto query)
		{
			var dir = query.SortDesc ? "DESC" : "ASC";
			var column = query.SortBy switch
			{
				"price" => "ps.UnitPrice",
				"name" => "p.ProductName",
				"id" => "p.ProductId",
				"brand" => "s.BrandName",
				"code" => "p.ProductCode",
				"supplier" => "su.SupplierName",
				"published" => "p.IsPublished",
				"created" => "p.CreatedDate",
				_ => null
			};

			if (column == null) return " ORDER BY p.ProductId DESC";
			if (column == "p.ProductId") return $" ORDER BY p.ProductId {dir}";
			return $" ORDER BY {column} {dir}, p.ProductId DESC";
		}
	}
}