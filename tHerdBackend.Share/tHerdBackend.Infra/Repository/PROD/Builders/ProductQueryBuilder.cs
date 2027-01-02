using System.Text;
using tHerdBackend.Core.DTOs.PROD;

namespace tHerdBackend.Infra.Repository.PROD.Builders
{
	/// <summary>
	/// 後台商品清單的查詢條件與排序
	/// </summary>
	public static class ProductQueryBuilder
	{
		public static string BuildWhere(ProductFilterQueryDto query)
		{
			var sql = new StringBuilder(" WHERE 1 = 1");
			if (query.ProductId.HasValue)
				sql.Append(" AND p.ProductId = @ProductId");
			if (!string.IsNullOrWhiteSpace(query.Keyword))
				sql.Append(" AND CHARINDEX(@Keyword, p.ProductName) > 0"); // 不用 LIKE，關鍵字裡的 % 與 _ 才會照字面比對
			if (query.BrandId.HasValue)
				sql.Append(" AND p.BrandId = @BrandId");
			if (query.ProductTypeId.HasValue)
				sql.Append(" AND EXISTS (SELECT 1 FROM PROD_ProductType tf WHERE tf.ProductId = p.ProductId AND tf.ProductTypeId = @ProductTypeId)");
			if (query.IsPublished.HasValue)
				sql.Append(" AND p.IsPublished = @IsPublished");
			return sql.ToString();
		}

		/// <summary>
		/// 排序欄位白名單（SortBy 是清單欄位的名稱，只接受這些值，不會直接拼進 SQL）。
		/// 最後一律補 ProductId，翻頁時順序才不會跳動。
		/// </summary>
		public static string BuildOrderClause(ProductFilterQueryDto query)
		{
			var dir = query.SortDesc ? "DESC" : "ASC";
			var column = query.SortBy switch
			{
				"productName" => "p.ProductName",
				"productId" => "p.ProductId",
				"brandName" => "s.BrandName",
				"productCode" => "p.ProductCode",
				"supplierName" => "su.SupplierName",
				"isPublished" => "p.IsPublished",
				"createdDate" => "p.CreatedDate",
				_ => null
			};

			if (column == null) return " ORDER BY p.ProductId DESC";
			if (column == "p.ProductId") return $" ORDER BY p.ProductId {dir}";
			return $" ORDER BY {column} {dir}, p.ProductId DESC";
		}
	}
}