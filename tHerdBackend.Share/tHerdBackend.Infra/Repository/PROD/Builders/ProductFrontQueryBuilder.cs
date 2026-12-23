using Dapper;
using System.Text;
using tHerdBackend.Core.DTOs.PROD;

namespace tHerdBackend.Infra.Repository.PROD.Builders
{
	/// <summary>
	/// 組合前台商品查詢的 SQL 條件與排序。
	/// 使用者輸入一律放進參數；直接寫進 SQL 的只有固定字串與整數（屬性編號、參數序號）。
	/// </summary>
	public static class ProductFrontQueryBuilder
    {
		/// <summary>
		/// 分類祖先路徑：只對分類設定表展開（每個分類 → 自己與所有上層分類），
		/// 再用 PROD_ProductType 對到商品。Depth 上限避免資料出現循環時無限遞迴。
		/// </summary>
		public const string TypeChainSql = @"
            DECLARE @TypeChain TABLE (
                BaseTypeId INT NOT NULL,
                ProductTypeId INT NOT NULL,
                FullPath NVARCHAR(MAX) NOT NULL,
                INDEX IX_TypeChain (BaseTypeId, ProductTypeId)
            );

            WITH TypeChainCte (BaseTypeId, ProductTypeId, ParentId, FullPath, Depth) AS (
                SELECT ptc.ProductTypeId, ptc.ProductTypeId, ptc.ParentId,
                       CAST(ptc.ProductTypeName AS NVARCHAR(MAX)), 0
                  FROM PROD_ProductTypeConfig ptc

                UNION ALL

                SELECT tc.BaseTypeId, p2.ProductTypeId, p2.ParentId,
                       CAST(p2.ProductTypeName + N' > ' + tc.FullPath AS NVARCHAR(MAX)), tc.Depth + 1
                  FROM PROD_ProductTypeConfig p2
                  JOIN TypeChainCte tc ON tc.ParentId = p2.ProductTypeId
                 WHERE tc.Depth < 20
            )
            INSERT INTO @TypeChain (BaseTypeId, ProductTypeId, FullPath)
            SELECT BaseTypeId, ProductTypeId, FullPath FROM TypeChainCte;";

		// 輸入上限（避免參數過多、查詢過大）
		public const int KeywordMaxLength = 100;
		public const int MaxIdList = 500;
		public const int MaxAttributeFilters = 10;
		public const int MaxAttributeValues = 20;

		public static bool IsHot(ProductFrontFilterQueryDto query) =>
			string.Equals(query.Other, "Hot", StringComparison.OrdinalIgnoreCase);

		public static bool NeedsTypeChain(ProductFrontFilterQueryDto query) =>
			query.ProductTypeId.HasValue || !string.IsNullOrWhiteSpace(query.Keyword);

		/// <summary>LIKE 的萬用字元當成一般文字</summary>
		private static string EscapeLike(string s) =>
			s.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");

		/// <summary>
		/// 組合查詢條件（WHERE 子句），參數一併加到 parameters
		/// </summary>
		public static void AppendFilters(StringBuilder sql, ProductFrontFilterQueryDto query, DynamicParameters parameters)
        {
			if (query.ProductId.HasValue)
			{
				sql.Append(" AND p.ProductId = @ProductId");
				parameters.Add("ProductId", query.ProductId);
			}

			// 多欄位模糊搜尋（商品名 + 品牌名 + 分類路徑），數字時也比對商品編號；整組在同一個括號內
			var keyword = query.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword))
			{
				if (keyword.Length > KeywordMaxLength)
					keyword = keyword[..KeywordMaxLength];

				parameters.Add("KeywordLike", "%" + EscapeLike(keyword) + "%");
				sql.Append(@"
                    AND (
                        p.ProductName LIKE @KeywordLike
                        OR s.BrandName LIKE @KeywordLike
                        OR EXISTS (
                            SELECT 1
                              FROM PROD_ProductType ptk
                              JOIN @TypeChain tck ON tck.BaseTypeId = ptk.ProductTypeId
                             WHERE ptk.ProductId = p.ProductId
                               AND tck.FullPath LIKE @KeywordLike
                        )");

				if (int.TryParse(keyword, out var keywordId))
				{
					parameters.Add("KeywordId", keywordId);
					sql.Append(" OR p.ProductId = @KeywordId");
				}

				sql.Append(" )");
			}

			// 分類（含所有下層分類）
			const string typeFilter = @"
                    AND EXISTS (
                        SELECT 1
                          FROM PROD_ProductType ptt
                          JOIN @TypeChain tct ON tct.BaseTypeId = ptt.ProductTypeId
                         WHERE ptt.ProductId = p.ProductId
                           AND tct.ProductTypeId = @ProductTypeId
                    )";

            // 同時具備 BrandId + ProductTypeId 時
            if (query.BrandId.HasValue && query.ProductTypeId.HasValue)
            {
                sql.Append(" AND p.BrandId = @BrandId");
                sql.Append(typeFilter);
				parameters.Add("BrandId", query.BrandId);
				parameters.Add("ProductTypeId", query.ProductTypeId);
            }
            else
            {
                // 品牌篩選（單選 / 多選兩者兼容）
                if (query.BrandIds != null && query.BrandIds.Any())
                {
                    sql.Append(" AND p.BrandId IN @BrandIds ");
					parameters.Add("BrandIds", query.BrandIds.Distinct().ToList());
                }
                else if (query.BrandId.HasValue)
                {
                    sql.Append(" AND p.BrandId = @BrandId ");
					parameters.Add("BrandId", query.BrandId);
                }

                // 類別
                if (query.ProductTypeId.HasValue)
				{
                    sql.Append(typeFilter);
					parameters.Add("ProductTypeId", query.ProductTypeId);
				}
            }

            // 價格篩選 — 使用與排序相同的 COALESCE 優先順序
            if (query.MinPrice.HasValue)
            {
                sql.Append(@"
                    AND COALESCE(
                        NULLIF(ps.SalePrice, 0),
                        NULLIF(ps.UnitPrice, 0),
                        NULLIF(ps.ListPrice, 0)
                    ) >= @MinPrice
                ");
				parameters.Add("MinPrice", query.MinPrice);
            }

            if (query.MaxPrice.HasValue && query.MaxPrice > 0)
            {
                sql.Append(@"
                    AND COALESCE(
                        NULLIF(ps.SalePrice, 0),
                        NULLIF(ps.UnitPrice, 0),
                        NULLIF(ps.ListPrice, 0)
                    ) <= @MaxPrice
                ");
				parameters.Add("MaxPrice", query.MaxPrice);
            }

            // 評分篩選（支援多選）：例如選 4、3 星 → 平均在 [4,5) 或 [3,4)
            // 只接受 0～5 的數值；有送評分但沒有合法值時視為查無資料
            if (query.Rating != null && query.Rating.Any())
            {
				var ratings = query.Rating
					.Where(r => !double.IsNaN(r) && r >= 0 && r <= 5)
					.Distinct()
					.ToList();

                sql.Append(" AND ( 0=1 ");
				for (int i = 0; i < ratings.Count; i++)
				{
					sql.Append($" OR (ISNULL(p.AvgRating, 0) >= @Rating{i} AND ISNULL(p.AvgRating, 0) < @Rating{i} + 1) ");
					parameters.Add($"Rating{i}", (decimal)ratings[i]);
				}
                sql.Append(")");
            }

            // 商品發佈狀態
            if (query.IsPublished.HasValue)
			{
				sql.Append(" AND p.IsPublished = @IsPublished");
				parameters.Add("IsPublished", query.IsPublished);
			}

            // 特殊標籤
            if (!string.IsNullOrWhiteSpace(query.Badge))
			{
                sql.Append(" AND p.Badge = @Badge");
				parameters.Add("Badge", query.Badge.Trim());
			}

            // 特殊「其他條件」：new = 30 天內上架（Hot 由 JOIN HotRank 處理）
            if (string.Equals(query.Other, "new", StringComparison.OrdinalIgnoreCase))
                sql.Append(" AND DATEDIFF(DAY, p.CreatedDate, GETDATE()) <= 30 ");

            // 多商品 ID 篩選
            if (query.ProductIdList != null && query.ProductIdList.Count > 0)
			{
                sql.Append(" AND p.ProductId IN @ProductIdList");
				parameters.Add("ProductIdList", query.ProductIdList.Distinct().ToList());
			}

            if (query.AttributeFilters != null && query.AttributeFilters.Any())
            {
                int index = 0;

                foreach (var attr in query.AttributeFilters)
                {
                    // 每個屬性用一層 EXISTS；AttributeId 是整數，直接寫入
                    sql.Append($@"
            AND EXISTS (
                SELECT 1
                FROM PROD_ProductAttribute pa{index}
                WHERE pa{index}.ProductId = p.ProductId
                  AND pa{index}.AttributeId = {attr.AttributeId}
        ");

                    // 若該屬性有多個選項，用 OR 組起來
					var values = attr.ValueNames?.Where(v => v != null).ToList() ?? new List<string>();
                    if (values.Count > 0)
                    {
                        sql.Append(" AND (");

                        for (int j = 0; j < values.Count; j++)
                        {
                            string paramName = $"Attr{index}_{j}";
							parameters.Add(paramName, values[j]);

                            sql.Append($@"
                    pa{index}.AttributeOptionId IN (
                        SELECT ao.AttributeOptionId
                        FROM PROD_AttributeOption ao
                        WHERE ao.AttributeId = pa{index}.AttributeId
                          AND (ao.OptionName = @{paramName} OR ao.OptionValue = @{paramName})
                    )");

                            if (j < values.Count - 1)
                                sql.Append(" OR ");
                        }

                        sql.Append(")");
                    }

                    sql.Append(")");
                    index++;
                }
            }
        }

        /// <summary>
        /// 組合排序子句（SortBy 白名單 + SortDesc + 熱銷順位）；最後補商品編號，讓分頁順序固定
        /// </summary>
        public static string BuildOrderClause(ProductFrontFilterQueryDto query)
		{
			var direction = query.SortDesc ? "DESC" : "ASC";

            // 熱銷商品：依名次排序（JOIN HotRank hr）
            if (IsHot(query))
                return " ORDER BY hr.RankNo ASC, p.ProductId DESC ";

            var column = (query.SortBy?.ToLower()) switch
			{
                "price" or "unitprice" or "billingprice" =>
					"COALESCE(NULLIF(ps.SalePrice, 0), NULLIF(ps.UnitPrice, 0), NULLIF(ps.ListPrice, 0))",
				"name" or "productname" => "p.ProductName",
				"brand" or "brandname" => "s.BrandName",
				"newest" or "createddate" => "p.CreatedDate",
                "rating" => "p.AvgRating",
                "id" or "productid" => "p.ProductId",
				_ => null
			};

			// 預設視為「相關性」＝最新
			if (column == null) return " ORDER BY p.ProductId DESC ";
			if (column == "p.ProductId") return $" ORDER BY p.ProductId {direction} ";
			return $" ORDER BY {column} {direction}, p.ProductId DESC ";
		}
	}
}
