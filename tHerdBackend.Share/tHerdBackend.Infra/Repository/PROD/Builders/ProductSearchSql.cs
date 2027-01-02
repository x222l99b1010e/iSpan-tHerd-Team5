using Dapper;
using System.Text;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Helpers;

namespace tHerdBackend.Infra.Repository.PROD.Builders
{
	/// <summary>
	/// 組合前台商品搜尋的 SQL。使用者輸入一律放進參數；直接寫進 SQL 的只有固定字串與整數（屬性編號、參數序號）
	/// </summary>
	public class ProductSearchSql
	{
		/// <summary>商品標籤在 SYS_Code 的位置</summary>
		public const string BadgeModule = "PROD";
		public const string BadgeCodeId = "02";

		private const string Price = "COALESCE(NULLIF(ps.SalePrice, 0), NULLIF(ps.UnitPrice, 0), 0)";

		/// <summary>
		/// 清單的價格、排序與價格篩選看哪一個規格，和商品頁預先選好的同一個：販售期間內、有現貨的優先，其中主要規格優先。
		/// 能不能販售的條件和 <see cref="SkuSale.SelectSaleInfo"/> 一樣，改了要兩邊一起改
		/// </summary>
		private const string ShownSku = @"
  OUTER APPLY (
	SELECT TOP 1 s.SalePrice, s.UnitPrice, s.ListPrice
	  FROM PROD_ProductSku s
	 CROSS APPLY (SELECT CASE WHEN s.IsActive = 1 AND s.StartDate <= @SaleNow AND (s.EndDate IS NULL OR s.EndDate >= @SaleToday)
	                           AND (s.SalePrice > 0 OR s.UnitPrice > 0) THEN 1 ELSE 0 END AS OnSale) sale
	 CROSS APPLY (SELECT CASE WHEN sale.OnSale = 1 AND s.StockQty > 0
	                           AND EXISTS (SELECT 1 FROM SUP_StockBatch b WHERE b.SkuId = s.SkuId AND b.Qty > 0 AND (b.ExpireDate IS NULL OR b.ExpireDate >= @SaleToday))
	                          THEN 1 ELSE 0 END AS InStock) stock
	 WHERE s.ProductId = p.ProductId
	 ORDER BY sale.OnSale DESC, stock.InStock DESC, CASE WHEN stock.InStock = 1 AND s.SkuId = p.MainSkuId THEN 0 ELSE 1 END, s.SkuId
  ) ps";

		/// <summary>可以排序的欄位，沒列在這裡的名稱會被擋下</summary>
		private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
		{
			["newest"] = "p.CreatedDate",
			["price"] = Price,
			["name"] = "p.ProductName",
			["brand"] = "b.BrandName",
			["rating"] = "ISNULL(p.AvgRating, 0)"
		};

		/// <summary>
		/// 每個分類連到自己與所有上層分類。先算好放進資料表變數，搜尋時再對到商品；Depth 避免分類互為上下層時停不下來
		/// </summary>
		private const string TypeChain = @"
DECLARE @TypeChain TABLE (BaseTypeId INT NOT NULL, ProductTypeId INT NOT NULL, TypeName NVARCHAR(200) NOT NULL, INDEX IX_TypeChain (BaseTypeId, ProductTypeId));
WITH Chain (BaseTypeId, ProductTypeId, ParentId, TypeName, Depth) AS (
	SELECT ProductTypeId, ProductTypeId, ParentId, ProductTypeName, 0 FROM PROD_ProductTypeConfig
	UNION ALL
	SELECT c.BaseTypeId, t.ProductTypeId, t.ParentId, t.ProductTypeName, c.Depth + 1
	  FROM PROD_ProductTypeConfig t
	  JOIN Chain c ON c.ParentId = t.ProductTypeId
	 WHERE c.Depth < 20
)
INSERT INTO @TypeChain (BaseTypeId, ProductTypeId, TypeName) SELECT BaseTypeId, ProductTypeId, TypeName FROM Chain;";

		private readonly ProductSearchDto _query;
		private readonly ProductScope _scope;
		private readonly StringBuilder _joins = new();
		private readonly StringBuilder _where = new();

		public DynamicParameters Parameters { get; } = new();

		public static bool CanSortBy(string? sortBy) => string.IsNullOrWhiteSpace(sortBy) || SortColumns.ContainsKey(sortBy);

		public ProductSearchSql(ProductSearchDto query, ProductScope scope)
		{
			_query = query;
			_scope = scope;

			AddScope();
			AddKeyword();
			AddFilters();
			AddAttributes();

			var now = TaiwanTime.Now;
			Parameters.Add("SaleNow", now);
			Parameters.Add("SaleToday", now.Date);
			Parameters.Add("Skip", (query.PageIndex - 1) * query.PageSize);
			Parameters.Add("Take", query.PageSize);
		}

		/// <summary>先找出這一頁的商品編號，再補齊這幾個商品的欄位；第二句是總筆數</summary>
		public string Build()
		{
			var from = $@"
  FROM PROD_Product p
  JOIN SUP_Brand b ON b.BrandId = p.BrandId{(NeedsPrice ? ShownSku : "")}{_joins}
 WHERE {(_scope.FavoriteUserNumberId == null ? "p.IsPublished = 1" : "1 = 1")}{_where}";

			return $@"{(NeedsTypeChain ? TypeChain : "")}
SELECT p.ProductId, p.ProductName, b.BrandName, p.Badge, code.CodeDesc AS BadgeName, img.FileUrl AS ImageUrl, p.IsPublished,
       ISNULL(p.MainSkuId, 0) AS MainSkuId, {Price} AS BillingPrice, ISNULL(ps.ListPrice, 0) AS ListPrice,
       ISNULL(p.AvgRating, 0) AS AvgRating, ISNULL(p.ReviewCount, 0) AS ReviewCount,
       (SELECT COUNT(*) FROM PROD_ProductFavorite f WHERE f.ProductId = p.ProductId) AS FavoriteCount,
       (SELECT COUNT(*) FROM PROD_ProductLike l WHERE l.ProductId = p.ProductId) AS LikeCount,
       page.FavoritedDate
  FROM (
	SELECT p.ProductId, {(_scope.FavoriteUserNumberId == null ? "NULL" : "mine.CreatedDate")} AS FavoritedDate, ROW_NUMBER() OVER (ORDER BY {OrderBy}) AS RowNo{from}
	 ORDER BY RowNo OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY
  ) page
  JOIN PROD_Product p ON p.ProductId = page.ProductId
  JOIN SUP_Brand b ON b.BrandId = p.BrandId{ShownSku}
  LEFT JOIN SYS_Code code ON code.ModuleId = '{BadgeModule}' AND code.CodeId = '{BadgeCodeId}' AND code.CodeNo = p.Badge
  OUTER APPLY (
	SELECT TOP 1 asset.FileUrl
	  FROM PROD_ProductImage i
	  JOIN SYS_AssetFile asset ON asset.FileId = i.ImgId AND asset.IsActive = 1 AND asset.IsDeleted = 0
	 WHERE i.ProductId = p.ProductId
	 ORDER BY i.IsMain DESC, i.OrderSeq, i.ImageId
  ) img
 ORDER BY page.RowNo;

SELECT COUNT(*){from};";
		}

		// 排序或篩選用到價格時，挑規格要在分頁之前；其他情況只替這一頁的商品挑
		private bool NeedsPrice => _query.MinPrice.HasValue || _query.MaxPrice.HasValue
			|| string.Equals(_query.SortBy, "price", StringComparison.OrdinalIgnoreCase);

		private bool NeedsTypeChain => _query.ProductTypeId.HasValue || Keyword.Length > 0;

		private string Keyword => _query.Keyword?.Trim() ?? "";

		/// <summary>最後都補商品編號，順序才會固定，換頁時不會重複或漏掉</summary>
		private string OrderBy
		{
			get
			{
				if (!string.IsNullOrWhiteSpace(_query.SortBy))
					return $"{SortColumns[_query.SortBy]} {(_query.SortDesc ? "DESC" : "ASC")}, p.ProductId DESC";
				if (_query.Hot) return "sold.RecentQty DESC, sold.TotalQty DESC, p.ProductId DESC";
				if (_scope.TagId != null) return "tagged.IsPrimary DESC, tagged.DisplayOrder, COALESCE(p.RevisedDate, p.CreatedDate) DESC, p.ProductId DESC";
				if (_scope.FavoriteUserNumberId != null) return "mine.CreatedDate DESC, p.ProductId DESC";
				return "p.CreatedDate DESC, p.ProductId DESC";
			}
		}

		private void AddScope()
		{
			if (_query.Hot)
			{
				_joins.Append($"\n  JOIN ({SalesRanking.SoldByProduct}) sold ON sold.ProductId = p.ProductId");
				Parameters.AddDynamicParams(SalesRanking.Parameters(TaiwanTime.Now));
			}
			if (_scope.TagId != null)
			{
				_joins.Append(@"
  JOIN CNT_ProductTag tagged ON tagged.ProductId = p.ProductId AND tagged.TagId = @TagId AND tagged.IsVisible = 1 AND tagged.IsDeleted = 0
  JOIN CNT_Tag tag ON tag.TagId = tagged.TagId AND tag.IsActive = 1");
				Parameters.Add("TagId", _scope.TagId);
			}
			if (_scope.FavoriteUserNumberId != null)
			{
				_joins.Append("\n  JOIN PROD_ProductFavorite mine ON mine.ProductId = p.ProductId AND mine.UserNumberId = @FavoriteUserNumberId");
				Parameters.Add("FavoriteUserNumberId", _scope.FavoriteUserNumberId);
			}
		}

		private void AddKeyword()
		{
			if (Keyword.Length == 0) return;

			var words = SearchSynonyms.Expand(WithoutSpaces(Keyword));
			for (var i = 0; i < words.Count; i++)
				Parameters.Add($"Word{i}", "%" + words[i].Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%");

			_where.Append($@"
   AND ({Has("p.ProductName")} OR {Has("b.BrandName")}
	    OR EXISTS (SELECT 1 FROM PROD_ProductType t JOIN @TypeChain c ON c.BaseTypeId = t.ProductTypeId
	                WHERE t.ProductId = p.ProductId AND ({Has("c.TypeName")}))");
			if (int.TryParse(Keyword, out var productId))
			{
				_where.Append(" OR p.ProductId = @KeywordId");
				Parameters.Add("KeywordId", productId);
			}
			_where.Append(')');

			// 商品名稱寫「維生素 C」，客人常打成「維生素C」，所以兩邊都拿掉空白再比
			string Has(string column) => string.Join(" OR ", words.Select((_, i) => $"REPLACE({column}, N' ', N'') LIKE @Word{i}"));
		}

		private static string WithoutSpaces(string text) => text.Replace(" ", "");

		private void AddFilters()
		{
			if (_query.ProductTypeId.HasValue)
				Add(@"EXISTS (SELECT 1 FROM PROD_ProductType t JOIN @TypeChain c ON c.BaseTypeId = t.ProductTypeId
	                WHERE t.ProductId = p.ProductId AND c.ProductTypeId = @ProductTypeId)", "ProductTypeId", _query.ProductTypeId);
			if (_query.ProductIds?.Count > 0) Add("p.ProductId IN @ProductIds", "ProductIds", _query.ProductIds.Distinct().ToList());
			if (_query.BrandIds?.Count > 0) Add("p.BrandId IN @BrandIds", "BrandIds", _query.BrandIds.Distinct().ToList());
			if (_query.MinPrice.HasValue) Add($"{Price} >= @MinPrice", "MinPrice", _query.MinPrice);
			if (_query.MaxPrice.HasValue) Add($"{Price} <= @MaxPrice", "MaxPrice", _query.MaxPrice);
			if (!string.IsNullOrWhiteSpace(_query.Badge)) Add("p.Badge = @Badge", "Badge", _query.Badge.Trim());
			if (_query.Rating?.Count > 0) Add("FLOOR(ISNULL(p.AvgRating, 0)) IN @Rating", "Rating", _query.Rating.Distinct().ToList());
		}

		private void Add(string condition, string name, object? value)
		{
			_where.Append($"\n   AND {condition}");
			Parameters.Add(name, value);
		}

		/// <summary>不同屬性要同時符合，同一個屬性的選項符合一個就算</summary>
		private void AddAttributes()
		{
			foreach (var (filter, index) in (_query.AttributeFilters ?? []).Where(f => f.ValueNames.Count > 0).Select((f, i) => (f, i)))
				Add($@"EXISTS (SELECT 1 FROM PROD_ProductAttribute a JOIN PROD_AttributeOption o ON o.AttributeOptionId = a.AttributeOptionId
	                WHERE a.ProductId = p.ProductId AND a.AttributeId = {filter.AttributeId} AND o.OptionName IN @Option{index})",
					$"Option{index}", filter.ValueNames.Distinct().ToList());
		}
	}
}
