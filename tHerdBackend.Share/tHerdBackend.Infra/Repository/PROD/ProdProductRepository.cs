using Dapper;
using Microsoft.EntityFrameworkCore;
using System.Text;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.DTOs.PROD.user;
using tHerdBackend.Core.Interfaces.Products;
using tHerdBackend.Core.Models;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Infra.Repository.Common;
using tHerdBackend.Infra.Repository.PROD.Assemblers;
using tHerdBackend.Infra.Repository.PROD.Builders;

namespace tHerdBackend.Infra.Repository.PROD
{
    /// <summary>
    /// 商品的清單與前台查詢、按讚、評價。後台編輯頁的讀寫見 <see cref="ProductEditRepository"/>
    /// </summary>
    public class ProdProductRepository : BaseRepository, IProdProductRepository
    {
        public ProdProductRepository(ISqlConnectionFactory factory, tHerdDBContext db) : base(factory, db)
        {
        }

		/// <summary>熱銷清單最多取幾筆，熱銷模式的分頁只在這個範圍內</summary>
		private const int HotListMax = 200;

		/// <summary>
		/// 前台: 查詢商品清單
		/// 先依條件篩出這一頁的商品編號，再補齊這些商品的欄位；
		/// 分類只對設定表（約一千筆）展開一次祖先路徑，不再對全部商品跑遞迴。
		/// 呼叫端（ProductsForApiService）已夾好頁碼與每頁筆數。
		/// </summary>
		public async Task<(IEnumerable<ProdProductSearchDto> list, int totalCount)> GetAllFrontAsync(
			ProductFrontFilterQueryDto query, CancellationToken ct = default)
		{
			var pageIndex = Math.Max(1, query.PageIndex);
			var pageSize = Math.Clamp(query.PageSize, 1, 100);
			var isHot = ProductFrontQueryBuilder.IsHot(query);

			// === Step 1. 熱銷模式：先取熱銷排名，沒有熱銷資料就直接回空結果 ===
			var hotList = new List<(int ProductId, int Rank)>();
			if (isHot)
			{
				hotList = (await GetOtherFilter(HotListMax, ct)).ToList();
				if (hotList.Count == 0)
					return (Enumerable.Empty<ProdProductSearchDto>(), 0);
			}

			var parameters = new DynamicParameters();
			parameters.Add("Skip", (pageIndex - 1) * pageSize);
			parameters.Add("Take", pageSize);

			// === Step 2. 篩選條件（分頁與計數共用）===
			var filters = new StringBuilder();
			ProductFrontQueryBuilder.AppendFilters(filters, query, parameters);

			var hotJoin = isHot ? " JOIN @HotRank hr ON hr.ProductId = p.ProductId " : "";
			var fromFiltered = $@"
                FROM PROD_Product p
                JOIN SUP_Brand s ON s.BrandId = p.BrandId
                LEFT JOIN PROD_ProductSku ps ON ps.SkuId = p.MainSkuId
                {hotJoin}
                WHERE 1 = 1 {filters}";

			var orderBy = ProductFrontQueryBuilder.BuildOrderClause(query);

			// === Step 3. 組 SQL ===
			var sql = new StringBuilder();

			// 分類篩選或關鍵字才需要分類祖先路徑
			if (ProductFrontQueryBuilder.NeedsTypeChain(query))
				sql.AppendLine(ProductFrontQueryBuilder.TypeChainSql);

			if (isHot)
			{
				// 用資料表變數，分頁與計數兩句都看得到；值只有整數（商品編號、名次），不是使用者輸入
				var values = string.Join(",", hotList.Select(x => $"({x.ProductId}, {x.Rank})"));
				sql.AppendLine("DECLARE @HotRank TABLE (ProductId INT PRIMARY KEY, RankNo INT NOT NULL);");
				sql.AppendLine($"INSERT INTO @HotRank (ProductId, RankNo) VALUES {values};");
			}

			sql.AppendLine($@"
                SELECT
                    p.ProductId, p.ProductName,
                    p.BrandId, s.BrandName,
                    p.SeoId, p.Badge, sc.CodeDesc BadgeName,
                    p.MainSkuId, p.AvgRating, p.ReviewCount,
                    img.FileUrl AS ImageUrl,
                    ps.ListPrice, ps.UnitPrice, ps.SalePrice,
                    (SELECT COUNT(*) FROM PROD_ProductFavorite f WHERE f.ProductId = p.ProductId) AS FavoriteCount,
                    (SELECT COUNT(*) FROM PROD_ProductLike l WHERE l.ProductId = p.ProductId) AS LikeCount
                FROM (
                    SELECT p.ProductId {fromFiltered}
                    {orderBy}
                    OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY
                ) pg
                JOIN PROD_Product p ON p.ProductId = pg.ProductId
                JOIN SUP_Brand s ON s.BrandId = p.BrandId
                LEFT JOIN PROD_ProductSku ps ON ps.SkuId = p.MainSkuId
                LEFT JOIN SYS_Code sc ON sc.ModuleId = 'PROD' AND sc.CodeId = '02' AND sc.CodeNo = p.Badge
                OUTER APPLY (
                    SELECT TOP 1 af.FileUrl
                      FROM PROD_ProductImage i
                      JOIN SYS_AssetFile af ON af.FileId = i.ImgId
                     WHERE i.ProductId = p.ProductId AND i.IsMain = 1
                     ORDER BY i.OrderSeq, i.ImageId
                ) img
                {hotJoin}
                {orderBy};

                SELECT COUNT(*) {fromFiltered};");

			// === Step 4. 查詢執行（錯誤交給呼叫端記錄，不吞掉）===
			var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
			try
			{
				using var multi = await conn.QueryMultipleAsync(
					new CommandDefinition(sql.ToString(), parameters, tx, cancellationToken: ct));
				var list = await multi.ReadAsync<ProdProductSearchDto>();
				var total = await multi.ReadSingleAsync<int>();

				return (list, total);
			}
			finally
			{
				if (needDispose) conn.Dispose();
			}
		}

        /// <summary>
        /// 熱銷商品：近一年訂單中出現次數最多的上架商品
        /// </summary>
        /// <param name="size">最多取幾筆</param>
        /// <param name="ct"></param>
        /// <returns></returns>
        private async Task<IEnumerable<(int ProductId, int Rank)>> GetOtherFilter(int size, CancellationToken ct = default)
        {
            var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
            try
            {
                var sql = @"
                    SELECT TOP (@Size)
                        oi.ProductId,
                        RANK() OVER (ORDER BY COUNT(1) DESC) AS RankNo
                    FROM ORD_Order o
                    INNER JOIN ORD_OrderItem oi ON oi.OrderId = o.OrderId
                    INNER JOIN PROD_Product p ON p.ProductId = oi.ProductId AND p.IsPublished = 1
                    WHERE o.CreatedDate >= DATEADD(YEAR, -1, GETDATE())
                    GROUP BY oi.ProductId
                    ORDER BY COUNT(1) DESC;
                ";

                return await conn.QueryAsync<(int ProductId, int Rank)>(
                    new CommandDefinition(sql, new { Size = size }, tx, cancellationToken: ct));
            }
            finally
            {
                if (needDispose) conn.Dispose();
            }
        }

		/// <summary>
		/// 後台商品清單。
		/// 分類不直接 JOIN：一個商品可有多個分類，JOIN 後同一商品會變多列，一頁顯示的商品數就會比每頁筆數少。
		/// </summary>
		public async Task<(IEnumerable<ProdProductDto> list, int totalCount)> GetAllAsync(
			ProductFilterQueryDto query, CancellationToken ct = default)
		{
			const string from = @"
                  FROM PROD_Product p
                  JOIN SUP_Brand s ON s.BrandId = p.BrandId
                  LEFT JOIN SUP_Supplier su ON su.SupplierId = s.SupplierId";
			var where = ProductQueryBuilder.BuildWhere(query);

			var sql = $@"
                SELECT p.ProductId, p.ProductName, p.ProductCode, s.BrandName, su.SupplierName,
                       p.IsPublished, p.Creator, p.CreatedDate, tc.ProductTypeName
                {from}
                  OUTER APPLY (
                      SELECT STRING_AGG(CONCAT(c.ProductTypeName, N'（' + parent.ProductTypeName + N'）'), N'、')
                             WITHIN GROUP (ORDER BY t.IsPrimary DESC, c.ProductTypeName) AS ProductTypeName
                        FROM PROD_ProductType t
                        JOIN PROD_ProductTypeConfig c ON c.ProductTypeId = t.ProductTypeId
                        LEFT JOIN PROD_ProductTypeConfig parent ON parent.ProductTypeId = c.ParentId
                       WHERE t.ProductId = p.ProductId
                  ) tc
                {where}
                {ProductQueryBuilder.BuildOrderClause(query)}
                OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;

                SELECT COUNT(*) {from} {where};";

			var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
			try
			{
				using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, new
				{
					Skip = (query.PageIndex - 1) * query.PageSize,
					Take = query.PageSize,
					query.ProductId,
					query.Keyword,
					query.BrandId,
					query.ProductTypeId,
					query.IsPublished
				}, tx, cancellationToken: ct));

				var list = (await multi.ReadAsync<ProdProductDto>()).ToList();
				var total = await multi.ReadSingleAsync<int>();

				var resolver = new UserNameResolver(_factory, _db);
				await resolver.LoadAsync(list.Select(x => x.Creator), ct);
				resolver.Apply(list);

				return (list, total);
			}
			finally
			{
				if (needDispose) conn.Dispose();
			}
		}

		/// <summary>
		/// 查詢單筆商品完整資料
		/// </summary>
		/// <param name="ProductId"></param>
		/// <param name="ct"></param>
		/// <returns></returns>
		public async Task<ProdProductDetailDto?> GetByIdAsync(int productId, int? skuId, CancellationToken ct = default)
        {
            var sql = @"SELECT p.ProductId, p.BrandId, b.BrandName, b.BrandCode, p.SeoId,
                           s.SupplierId, s.SupplierName, p.ProductCode, p.ProductName,
                           p.ShortDesc, p.FullDesc, p.IsPublished, p.Weight, 
                           p.badge, sc.CodeDesc BadgeName, p.MainSkuId, p.AvgRating, p.ReviewCount,
                           p.VolumeCubicMeter, p.VolumeUnit, p.Creator, 
                           p.CreatedDate, p.Reviser, p.RevisedDate,
                            CASE 
                                WHEN b.DiscountRate > 0 AND b.DiscountRate < 1
                                     AND CAST(GETDATE() AS date) BETWEEN b.StartDate AND b.EndDate
                                THEN b.DiscountRate
                                ELSE NULL
                            END AS BrandDiscountRate,

                            CASE 
                                WHEN b.DiscountRate > 0 AND b.DiscountRate < 1
                                     AND CAST(GETDATE() AS date) BETWEEN b.StartDate AND b.EndDate
                                THEN b.StartDate
                                ELSE NULL
                            END AS BrandDiscountStart,

                            CASE 
                                WHEN b.DiscountRate > 0 AND b.DiscountRate < 1
                                     AND CAST(GETDATE() AS date) BETWEEN b.StartDate AND b.EndDate
                                THEN b.EndDate
                                ELSE NULL
                            END AS BrandDiscountEnd
                      FROM PROD_Product p
                      JOIN SUP_Brand b ON b.BrandId=p.BrandId
                      JOIN SUP_Supplier s ON s.SupplierId=b.SupplierId
                      LEFT JOIN SYS_Code sc ON sc.ModuleId = 'PROD' AND sc.CodeId = '02' AND sc.CodeNo=p.Badge
                     WHERE p.ProductId=@ProductId;";

            var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
            try
            {
                var item = await conn.QueryFirstOrDefaultAsync<ProdProductDetailDto>(new CommandDefinition(sql, new { ProductId = productId }, tx, cancellationToken: ct));
                if (item == null) return null;

                var assembler = new ProductAssembler(_db, _factory);
                await assembler.AssembleDetailsAsync(item, skuId, conn, tx, ct);

                var resolver = new UserNameResolver(_factory, _db);
                await resolver.LoadAsync(new[] { item.Creator, item.Reviser ?? 0 }, ct);
                resolver.Apply(item);

                return item;
            }
            finally
            {
                if (needDispose) conn.Dispose();
            }
        }

        /// <summary>
        /// 取得商品分類樹狀結構（含子分類）
        /// 用於前台 MegaMenu 或分類篩選
        /// </summary>
        public async Task<List<ProductTypeTreeDto>> GetProductTypeTreeAsync(int? id, CancellationToken ct = default)
        {
            const string sql = @"
                ;WITH RecursiveTypes AS (
                    -- 起點：指定的 ProductTypeId
                    SELECT ProductTypeId, ParentId, ProductTypeCode, ProductTypeName, OrderSeq, IsActive
                    FROM PROD_ProductTypeConfig
                    WHERE ProductTypeId = @Id AND IsActive = 1

                    UNION ALL

                    -- 遞迴抓出所有子節點
                    SELECT c.ProductTypeId, c.ParentId, c.ProductTypeCode, c.ProductTypeName, c.OrderSeq, c.IsActive
                    FROM PROD_ProductTypeConfig c
                    INNER JOIN RecursiveTypes p ON c.ParentId = p.ProductTypeId
                    WHERE c.IsActive = 1
                )
                SELECT * FROM RecursiveTypes
                ORDER BY ParentId, OrderSeq, ProductTypeName;
            ";

            var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
            try
            {
                var list = (await conn.QueryAsync<ProductTypeTreeDto>(
                    new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct))).ToList();

                if (!list.Any())
                    return new List<ProductTypeTreeDto>();

                // === Step 1. 建立查找字典 ===
                var lookup = list.ToDictionary(x => x.ProductTypeId, x => x);

                // === Step 2. 初始化 Children ===
                foreach (var item in list)
                {
                    item.Children = new List<ProductTypeTreeNodeDto>();
                }

                // === Step 3. 將子節點加入父節點 ===
                foreach (var item in list)
                {
                    if (item.ParentId.HasValue && lookup.TryGetValue(item.ParentId.Value, out var parent))
                    {
                        parent.Children.Add(new ProductTypeTreeNodeDto
                        {
                            ProductTypeId = item.ProductTypeId,
                            ParentId = item.ParentId,
                            ProductTypeCode = item.ProductTypeCode,
                            ProductTypeName = item.ProductTypeName,
                            OrderSeq = item.OrderSeq,
                            IsActive = item.IsActive,
                            Children = new List<ProductTypeTreeNodeDto>()
                        });
                    }
                }

                // === Step 4. 找出根節點（即傳入的 id 對應節點） ===
                var roots = list.Where(x => x.ProductTypeId == id).ToList();

                return roots;
            }
            finally
            {
                if (needDispose) conn.Dispose();
            }
        }

		/// <summary>
		/// 按讚或取消讚（由 API 傳入使用者ID）
		/// </summary>
		public async Task<(bool IsLiked, string Message)> ToggleLikeAsync(int userNumberId, int productId, CancellationToken ct = default)
		{
			if (productId <= 0 || userNumberId <= 0)
				throw new ArgumentException("商品 ID 或 使用者 ID 錯誤");

			var (conn, _, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
			try
			{
				// 檢查是否已經按讚過
				var exists = await conn.ExecuteScalarAsync<bool>(
					"SELECT COUNT(1) FROM PROD_ProductLike WHERE ProductId = @ProductId AND UserNumberId = @UserId",
					new { ProductId = productId, UserId = userNumberId });

				if (exists)
				{
					await conn.ExecuteAsync(
						"DELETE FROM PROD_ProductLike WHERE ProductId = @ProductId AND UserNumberId = @UserId",
						new { ProductId = productId, UserId = userNumberId });
					return (false, "已取消按讚");
				}
				else
				{
					try
					{
						await conn.ExecuteAsync(
							"INSERT INTO PROD_ProductLike (ProductId, UserNumberId) VALUES (@ProductId, @UserId)",
							new { ProductId = productId, UserId = userNumberId });
					}
					catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number is 2627 or 2601)
					{
						// 同一個人同時送出兩次：另一個請求已經新增，結果一樣是已按讚
					}
					return (true, "已按讚");
				}
			}
			finally
			{
				if (needDispose) conn.Dispose();
			}
		}

		/// <summary>
		/// 檢查使用者是否對指定商品按讚過
		/// </summary>
		public async Task<bool> HasUserLikedProductAsync(int userNumberId, int productId, CancellationToken ct = default)
		{
			if (userNumberId <= 0 || productId <= 0)
				return false;

			var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
			try
			{
				var sql = @"SELECT COUNT(1) 
                    FROM PROD_ProductLike 
                    WHERE ProductId = @ProductId AND UserNumberId = @UserId";
				var count = await conn.ExecuteScalarAsync<int>(sql, new { ProductId = productId, UserId = userNumberId }, tx);
				return count > 0;
			}
			finally
			{
				if (needDispose) conn.Dispose();
			}
		}

        /// <summary>
        /// 取得商品統計數據（按讚數、收藏數）
        /// </summary>
        /// <param name="productId"></param>
        /// <returns></returns>
		public async Task<ProductStatsDto> GetProductStats(int productId)
		{
			var favoriteCount = await _db.ProdProductFavorites.CountAsync(f => f.ProductId == productId);
			var likeCount = await _db.ProdProductLikes.CountAsync(l => l.ProductId == productId);

			return new ProductStatsDto
            {
				FavoriteCount = favoriteCount,
				LikeCount = likeCount
			};
		}

        public async Task<bool> HasUserPurchasedProductAsync(int userNumberId, int productId, CancellationToken ct)
        {
            var completedStatus = new[] { "completed" };
            return await _db.OrdOrders
                .AsNoTracking()
                .Where(o => o.UserNumberId == userNumberId)
                .Where(o => completedStatus.Contains(o.OrderStatusId))
                .AnyAsync(o => _db.OrdOrderItems
                    .Any(i => i.OrderId == o.OrderId && i.ProductId == productId), ct);
        }

        // 評價欄位長度（PROD_ProductReview.Title nvarchar(100)、Content nvarchar(2000)）
        private const int ReviewTitleMax = 100;
        private const int ReviewContentMax = 2000;

        /// <summary>
        /// 提交評價：只有買過（訂單完成）的會員能評，同一會員同一商品只能評一次，評分 1～5。
        /// userNumberId 由呼叫端取自登入資訊。
        /// </summary>
        public async Task<(bool Success, string Message)> SubmitReviewAsync(int userNumberId, SubmitReviewDto dto, CancellationToken ct)
        {
            // 1 檢查輸入
            if (userNumberId <= 0)
                return (false, "請先登入再撰寫評價");
            if (dto == null || dto.ProductId <= 0)
                return (false, "商品資訊錯誤");
            if (dto.Rating < 1 || dto.Rating > 5)
                return (false, "評分需為 1～5 顆星");

            var title = (dto.Title ?? string.Empty).Trim();
            var content = (dto.Content ?? string.Empty).Trim();
            if (content.Length == 0)
                return (false, "請填寫評價內容");
            if (title.Length > ReviewTitleMax)
                return (false, $"標題最多 {ReviewTitleMax} 字");
            if (content.Length > ReviewContentMax)
                return (false, $"評價內容最多 {ReviewContentMax} 字");

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            // 2 鎖住商品，同一商品的評價依序處理（避免重複送出與平均分數算錯）
            var product = await _db.ProdProducts
                .FromSqlInterpolated($"SELECT * FROM PROD_Product WITH (UPDLOCK, ROWLOCK) WHERE ProductId = {dto.ProductId}")
                .FirstOrDefaultAsync(ct);
            if (product == null || !product.IsPublished)
                return (false, "找不到商品");

            // 3 必須買過，且還沒評過
            if (!await HasUserPurchasedProductAsync(userNumberId, dto.ProductId, ct))
                return (false, "請先購買後才能撰寫評價");

            var reviewed = await _db.ProdProductReviews
                .AnyAsync(r => r.ProductId == dto.ProductId && r.UserNumberId == userNumberId, ct);
            if (reviewed)
                return (false, "您已經評價過這個商品");

            // 4 建立新評價紀錄
            var review = new ProdProductReview
            {
                ProductId = dto.ProductId,
                UserNumberId = userNumberId,
                Rating = (byte)dto.Rating,
                Title = title,
                Content = content,
                CreatedDate = DateTime.UtcNow,
                IsApproved = true // 預設通過審核
            };

            _db.ProdProductReviews.Add(review);
            await _db.SaveChangesAsync(ct);

            // 5 重新計算平均評分與評價數（在資料庫算，不把全部評分載回來）
            var stats = await _db.ProdProductReviews
                .Where(r => r.ProductId == dto.ProductId)
                .GroupBy(r => r.ProductId)
                .Select(g => new { Avg = g.Average(r => (decimal)r.Rating), Count = g.Count() })
                .FirstAsync(ct);

            product.AvgRating = Math.Round(stats.Avg, 1, MidpointRounding.AwayFromZero); // 四捨五入至 1 位小數
            product.ReviewCount = stats.Count;
            product.RevisedDate = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            await tx.CommitAsync(ct);
            return (true, "評價提交成功");
        }
    }
}
