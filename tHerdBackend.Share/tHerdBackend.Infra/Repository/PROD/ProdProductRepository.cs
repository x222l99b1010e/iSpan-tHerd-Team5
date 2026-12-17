//using CsvHelper;
using Dapper;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Text;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.DTOs.PROD.user;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.Products;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Models;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Infra.Repository.Common;
using tHerdBackend.Infra.Repository.PROD.Assemblers;
using tHerdBackend.Infra.Repository.PROD.Builders;
using tHerdBackend.Infra.Repository.PROD.Services;
using static Dapper.SqlMapper;

namespace tHerdBackend.Infra.Repository.PROD
{
    /// <summary>
    /// 主查詢與維護商品資料入口
    /// </summary>
    public class ProdProductRepository : BaseRepository, IProdProductRepository
    {
        //private readonly ISqlConnectionFactory _factory;     // 給「純查詢」或「無交易時」使用
        //private readonly tHerdDBContext _db;                 // 寫入與交易來源
        private readonly ICurrentUser _currentUser;          // 目前登入使用者

        private readonly UserManager<ApplicationUser>? _userMgr;    // Identity UserManager (後台有 Identity 時使用)
        private readonly SignInManager<ApplicationUser>? _signInMgr;// Identity SignInManager (後台有 Identity 時使用)

        private readonly ProductRelationService _relationSvc; // 商品關聯服務

        public ProdProductRepository(ISqlConnectionFactory factory, tHerdDBContext db,
            ICurrentUser currentUser, UserManager<ApplicationUser>? userMgr = null, SignInManager<ApplicationUser>? signInMgr = null)
            : base(factory, db)
        {
            _currentUser = currentUser;
            _userMgr = userMgr;
            _signInMgr = signInMgr;
            _relationSvc = new ProductRelationService();
        }

        /// <summary>
        /// 取得所有有效分類
        /// </summary>
        /// <param name="ct"></param>
        /// <returns></returns>
        public async Task<List<ProdProductTypeConfigDto>> GetAllProductTypesAsync(CancellationToken ct = default)
        {
            string sql = @"SELECT ProductTypeId, ParentId, ProductTypeCode, 
                            ProductTypeName
                            FROM PROD_ProductTypeConfig
                            WHERE IsActive=1
                            ORDER BY OrderSeq";

            var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
            try
            {
                var cmd = new CommandDefinition(sql, transaction: tx, cancellationToken: ct);
                return conn.Query<ProdProductTypeConfigDto>(cmd).ToList();
			}
            finally
            {
                if (needDispose) conn.Dispose();
            }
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
        /// 查詢商品清單
        /// </summary>
        /// <param name="query"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        public async Task<(IEnumerable<ProdProductDto> list, int totalCount)> GetAllAsync(
			ProductFilterQueryDto query, CancellationToken ct = default)
		{

			// === Step 1. 篩選用的資料來源（分頁與總筆數共用） ===
			// 不 JOIN 商品分類：一個商品可有多個分類，JOIN 後同一商品會變多列，
			// 分頁就會把這些列各算一筆，一頁顯示的商品數比每頁筆數少。
			var filtered = new StringBuilder(@"
                  FROM PROD_Product p
                  JOIN SUP_Brand s ON s.BrandId=p.BrandId
                  LEFT JOIN SUP_Supplier su ON su.SupplierId=s.SupplierId
                  LEFT JOIN PROD_ProductSku ps ON ps.SkuId=p.MainSkuId ");

			// 價格區間才需要算各 SKU 的最低／最高價
			if (query.MinPrice.HasValue || query.MaxPrice.HasValue)
				filtered.Append(@"
                  LEFT JOIN (
                      SELECT ProductId, 
                             MIN(COALESCE(SalePrice, UnitPrice)) AS MinSkuPrice,
                             MAX(COALESCE(SalePrice, UnitPrice)) AS MaxSkuPrice
                        FROM PROD_ProductSku
                       WHERE IsActive = 1
                       GROUP BY ProductId
                  ) sp ON sp.ProductId = p.ProductId ");

			filtered.Append(" WHERE 1 = 1 ");

			// === Step 2. 條件過濾 ===
			ProductQueryBuilder.AppendFilters(filtered, query);

			// === Step 3. 先取這一頁的商品編號，再補齊欄位與分類名稱 ===
			var orderBy = ProductQueryBuilder.BuildOrderClause(query);
			var sql = new StringBuilder($@"
                SELECT p.ProductId, p.ProductName, su.SupplierId, su.SupplierName,
                       p.BrandId, s.BrandName, p.SeoId, p.ProductCode,
                       p.ShortDesc, p.FullDesc, p.IsPublished, p.Badge, 
                       p.Weight, p.VolumeCubicMeter, p.VolumeUnit, p.Creator,
                       p.CreatedDate, p.Reviser, p.RevisedDate, 
                       p.mainSkuId, af.FileUrl ImageUrl, 
                       ps.ListPrice, ps.UnitPrice, ps.SalePrice, tc.ProductTypeName
                  FROM (
                      SELECT p.ProductId {filtered}
                      {orderBy}
                      OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY
                  ) pg
                  JOIN PROD_Product p ON p.ProductId = pg.ProductId
                  JOIN SUP_Brand s ON s.BrandId=p.BrandId
                  LEFT JOIN SUP_Supplier su ON su.SupplierId=s.SupplierId
                  LEFT JOIN PROD_ProductType t ON t.ProductId=p.ProductId
                  LEFT JOIN PROD_ProductTypeConfig tc ON tc.ProductTypeId=t.ProductTypeId
                  LEFT JOIN PROD_ProductSku ps ON ps.SkuId=p.MainSkuId
                  LEFT JOIN SYS_SeoMetaAsset sma ON sma.SeoId=p.SeoId AND sma.IsPrimary=1
                  LEFT JOIN SYS_AssetFile af ON af.FileId=sma.FileId
                {orderBy} ");

			// === Step 4. 統計筆數 ===
			var countSql = new StringBuilder($"SELECT COUNT(*) {filtered}");

			// === Step 5. 查詢執行 ===
			var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
			try
			{
				// 查詢參數
				var parameters = new
				{
					Skip = (query.PageIndex - 1) * query.PageSize,
					Take = query.PageSize,
					query.ProductId,
					query.Keyword,
					query.BrandId,
					query.ProductTypeId,
					query.MinPrice,
					query.MaxPrice,
					query.IsPublished
				};

				// 查詢
				var multiSql = $"{sql}; {countSql};";
				using var multi = await conn.QueryMultipleAsync(multiSql, parameters, tx);

				// 讀清單
				var raw = await multi.ReadAsync<ProdProductDto>();

				// 讀總數
				var total = await multi.ReadSingleAsync<int>();


				// 整理類別名稱集合
				var list = raw.GroupBy(p => p.ProductId).Select(g =>
				{
					var first = g.First();
					first.ProductTypeDesc = g
						.Select(x => x.ProductTypeName ?? string.Empty)
						.Where(n => !string.IsNullOrEmpty(n))
						.Distinct()
						.ToList();
					return first;
				}).ToList();

				// === Step 7. 補 Creator / Reviser 名稱 ===
				if (query.IsFrontEnd != true)  // 自訂 flag，前台不載入
				{
					var resolver = new UserNameResolver(_factory, _db);
					await resolver.LoadAsync(list.SelectMany(x => new[] { x.Creator, x.Reviser ?? 0 }), ct);
					resolver.Apply(list);
				}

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

        // 新增
        public async Task<int> AddAsync(ProdProductDetailDto dto, CancellationToken ct = default)
        {
            var userNumberId = await GetCurrentUserNumberIdAsync(ct);

            var (conn, _, _) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
            using var tran = conn.BeginTransaction();

            try
            {
                // === 1. 新增 Product 主檔 ===
                var productId = await conn.ExecuteScalarAsync<int>(@"
                    INSERT INTO PROD_Product
                    (BrandId, SeoId, ProductCode, ProductName,
                     ShortDesc, FullDesc, IsPublished, Weight,
                     VolumeCubicMeter, VolumeUnit, Creator, CreatedDate,
                     Reviser, RevisedDate)
                    OUTPUT INSERTED.ProductId
                    VALUES
                    (@BrandId, @SeoId, @ProductCode, @ProductName,
                     @ShortDesc, @FullDesc, @IsPublished, @Weight,
                     @VolumeCubicMeter, @VolumeUnit, @Creator, SYSDATETIME(),
                     @Reviser, SYSDATETIME());",
                    new
                    {
                        dto.BrandId,
                        dto.SeoId,
                        ProductCode = string.Empty,
                        ProductName = dto.ProductName?.Trim(),
                        dto.ShortDesc,
                        dto.FullDesc,
                        dto.IsPublished,
                        dto.Weight,
                        dto.VolumeCubicMeter,
                        dto.VolumeUnit,
                        Creator = userNumberId,
                        Reviser = userNumberId
                    }, tran);

                // 更新正式 ProductCode
                var newProductCode = "P" + productId.ToString("D4");
                await conn.ExecuteAsync(
                    "UPDATE PROD_Product SET ProductCode=@ProductCode WHERE ProductId=@ProductId",
                    new { ProductCode = newProductCode, ProductId = productId }, tran);

                dto.ProductId = productId;
                dto.ProductCode = newProductCode;

                // === 共用處理 ===
                await UpsertRelationsAsync(conn, tran, dto);

                // 新增時選的圖片也一起存
                await UpsertImagesAsync(conn, tran, dto);

                tran.Commit();
                return productId;
            }
            catch
            {
                tran.Rollback();
                throw;
            }
        }

		/// <summary>
		/// 檢查 條碼
		/// </summary>
		/// <param name="barcodes"></param>
		/// <param name="excludeSkuIds"></param>
		/// <returns></returns>
		public async Task<List<string>> GetDuplicateBarcodesAsync(IEnumerable<string> barcodes, IEnumerable<int> excludeSkuIds)
		{
			return await _db.ProdProductSkus
				.Where(s => barcodes.Contains(s.Barcode) && !excludeSkuIds.Contains(s.SkuId))
				.Select(s => s.Barcode)
				.ToListAsync();
		}

        // 修改
        public async Task<bool> UpdateAsync(ProdProductDetailDto dto, CancellationToken ct = default)
        {
            var userNumberId = await GetCurrentUserNumberIdAsync(ct);

			var (conn, _, _) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
            using var tran = conn.BeginTransaction();

            try
            {
                // === 1. 更新 Product 主檔 ===
                // ProductCode 由新增時產生，不接受表單修改；SeoId 不在表單上，保留原值
                var affected = await conn.ExecuteAsync(@"
                        UPDATE PROD_Product
                        SET BrandId          = @BrandId,
                            ProductName      = @ProductName,
                            ShortDesc        = @ShortDesc,
                            FullDesc         = @FullDesc,
                            IsPublished      = @IsPublished,
                            Weight           = @Weight,
                            VolumeCubicMeter = @VolumeCubicMeter,
                            VolumeUnit       = @VolumeUnit,
                            Reviser          = @Reviser,
                            RevisedDate      = SYSDATETIME()
                        WHERE ProductId = @ProductId;",
                    new
                    {
                        dto.BrandId,
                        ProductName = dto.ProductName?.Trim(),
                        dto.ShortDesc,
                        dto.FullDesc,
                        dto.IsPublished,
                        dto.Weight,
                        dto.VolumeCubicMeter,
                        dto.VolumeUnit,
                        Reviser = userNumberId,
                        dto.ProductId
                    }, tran);

                if (affected == 0)
                    throw new UserFacingException("找不到這個商品，可能已被刪除");

                // === 共用處理 ===
                await UpsertRelationsAsync(conn, tran, dto);

                await UpsertImagesAsync(conn, tran, dto);

                tran.Commit();
                return true;
            }
            catch
            {
                tran.Rollback();
                throw;
            }
        }

        /// <summary>
        /// 取得目前登入者的會員編號；找不到時不允許存檔（避免寫入空的建立者／修改者）
        /// </summary>
        private async Task<int> GetCurrentUserNumberIdAsync(CancellationToken ct)
        {
            int? userNumberId;

            if (_userMgr != null) // 後台有 Identity
            {
                var u = await _userMgr.Users.AsNoTracking()
                             .FirstOrDefaultAsync(x => x.Id == _currentUser.Id, ct);
                userNumberId = u?.UserNumberId;
            }
            else
            {
                // 前台沒有 Identity，就用 JWT 的 userId
                userNumberId = int.TryParse(_currentUser.Id, out var parsed) ? parsed : null;
            }

            if (userNumberId is null or <= 0)
                throw new UserFacingException("找不到登入者，請重新登入後再存檔");

            return userNumberId.Value;
        }

        /// <summary>
        /// 圖片處理
        /// </summary>
        /// <param name="conn"></param>
        /// <param name="tran"></param>
        /// <param name="dto"></param>
        /// <returns></returns>
        private async Task UpsertImagesAsync(IDbConnection conn, IDbTransaction tran, ProdProductDetailDto dto)
        {
            // 同一張圖只算一次
            var images = (dto.Images ?? new())
                .Where(i => i != null && i.ImgId > 0)
                .GroupBy(i => i.ImgId)
                .Select(g => g.First())
                .ToList();
            var imgIds = images.Select(i => i.ImgId).ToList();

            // === Step 1: 刪除舊的圖片關聯 ===
            await conn.ExecuteAsync(
                "DELETE FROM PROD_ProductImage WHERE ProductId = @ProductId AND ImgId NOT IN @ImgIds;",
                new { dto.ProductId, ImgIds = imgIds }, tran);

            if (images.Count == 0) return;

            // 既有的關聯：ImgId → ImageId（只查本商品）
            var savedImageIds = (await conn.QueryAsync<(int ImgId, int ImageId)>(
                "SELECT ImgId, ImageId FROM PROD_ProductImage WHERE ProductId = @ProductId AND ImgId IS NOT NULL;",
                new { dto.ProductId }, tran))
                .GroupBy(x => x.ImgId)
                .ToDictionary(g => g.Key, g => g.First().ImageId);

            // 主圖有唯一索引（每個商品一張），先全部取消再依表單設定
            await conn.ExecuteAsync(
                "UPDATE PROD_ProductImage SET IsMain = 0 WHERE ProductId = @ProductId AND IsMain = 1;",
                new { dto.ProductId }, tran);

            // 表單只送 ImgId，依畫面順序排列：第一張是主圖，順序就是位置
            // SKU 對應不在表單上，既有的保留，新加入的不指定 SKU
            for (int i = 0; i < images.Count; i++)
            {
                var img = images[i];
                var isMain = i == 0;
                var orderSeq = i + 1;

                if (!savedImageIds.TryGetValue(img.ImgId, out var imageId))
                {
                    // === 需要新建 圖片 ===
                    await conn.ExecuteAsync(
                        @" INSERT INTO PROD_ProductImage
                           (ProductId, SkuId, ImgId, IsMain, OrderSeq)
                          VALUES
                          (@ProductId, @SkuId, @ImgId, @IsMain, @OrderSeq); ",
                        new
                        {
                            dto.ProductId,
                            SkuId = (int?)null,
                            img.ImgId,
                            IsMain = isMain,
                            OrderSeq = orderSeq
                        }, tran);
                }
                else
                {
                    // === 更新圖片關聯資料 ===
                    await conn.ExecuteAsync(
                        @" UPDATE PROD_ProductImage
                           SET IsMain  = @IsMain,
                               OrderSeq= @OrderSeq
                         WHERE ImageId = @ImageId AND ProductId = @ProductId; ",
                        new
                        {
                            IsMain = isMain,
                            OrderSeq = orderSeq,
                            ImageId = imageId,
                            dto.ProductId
                        }, tran);
                }
            }
        }

        private async Task UpsertRelationsAsync(IDbConnection conn, IDbTransaction tran, ProdProductDetailDto dto)
        {
            var skus = dto.Skus ?? new();
            if (skus.Count == 0 || skus.Any(s => s == null))
                throw new UserFacingException("至少需要一筆 SKU");

            // === 1. 商品分類（先存，SKU 編碼要用主分類代碼） ===
            await conn.ExecuteAsync(
				"DELETE FROM PROD_ProductType WHERE ProductId = @ProductId",
                new { dto.ProductId }, tran);

            var types = (dto.Types ?? new())
                .Where(t => t != null && t.ProductTypeId > 0)
                .GroupBy(t => t.ProductTypeId)
                .Select(g => g.OrderByDescending(t => t.IsPrimary).First());

            foreach (var t in types)
            {
                await conn.ExecuteAsync(
                    @"INSERT INTO PROD_ProductType (ProductTypeId, ProductId, IsPrimary)
                          VALUES (@ProductTypeId, @ProductId, @IsPrimary);",
                    new { t.ProductTypeId, dto.ProductId, t.IsPrimary }, tran);
            }

            // === 2. 編碼用的商品代碼、品牌代碼、主分類代碼：在交易內一次查出，不用表單帶來的值 ===
            var codes = await conn.QueryFirstOrDefaultAsync<(string? ProductCode, string? BrandCode, string? ProductTypeCode)>(@"
                SELECT p.ProductCode, b.BrandCode,
                       (SELECT TOP 1 tc.ProductTypeCode
                          FROM PROD_ProductType t
                          JOIN PROD_ProductTypeConfig tc ON tc.ProductTypeId = t.ProductTypeId
                         WHERE t.ProductId = p.ProductId AND t.IsPrimary = 1) AS ProductTypeCode
                  FROM PROD_Product p
                  LEFT JOIN SUP_Brand b ON b.BrandId = p.BrandId
                 WHERE p.ProductId = @ProductId;",
                new { dto.ProductId }, tran);

            if (codes.ProductCode == null)
                throw new UserFacingException("找不到這個商品，可能已被刪除");

            dto.ProductCode = codes.ProductCode;
            dto.BrandCode = codes.BrandCode ?? "BR";
            dto.ProductTypeCode = codes.ProductTypeCode ?? "PT";

            // === 3. SKU ===
            // 表單帶回的既有 SKU 必須屬於這個商品
            var ownSkuIds = (await conn.QueryAsync<int>(
                "SELECT SkuId FROM PROD_ProductSku WHERE ProductId = @ProductId;",
                new { dto.ProductId }, tran)).ToHashSet();

            var isNewSku = new bool[skus.Count];
            var formSkuIds = new HashSet<int>();   // 表單上的既有 SKU，用來對規格值

            for (int i = 0; i < skus.Count; i++)
            {
                var sku = skus[i];
                var specCode = sku.SpecCode?.Trim();
                var barcode = string.IsNullOrWhiteSpace(sku.Barcode) ? null : sku.Barcode.Trim();

                if (sku.SkuId > 0)
                {
                    if (!ownSkuIds.Contains(sku.SkuId) || !formSkuIds.Add(sku.SkuId))
                        throw new UserFacingException($"第 {i + 1} 筆 SKU 的編號有誤，請重新整理後再存檔");
                }
                else
                {
                    // 新 SKU：先用暫時編碼插入取得編號，下面再產生正式編碼；庫存一律從 0 開始（只由進貨／訂單異動）
                    isNewSku[i] = true;
                    sku.SkuId = await conn.ExecuteScalarAsync<int>(
                        @"INSERT INTO PROD_ProductSku
                  (ProductId, SpecCode, SkuCode, Barcode,
                   CostPrice, ListPrice, UnitPrice, SalePrice,
                   StockQty, SafetyStockQty, ReorderPoint, MaxStockQty,
                   IsAllowBackorder, ShelfLifeDays, StartDate, EndDate, IsActive)
                  OUTPUT INSERTED.SkuId
                  VALUES
                  (@ProductId, @SpecCode, @SkuCode, @Barcode,
                   @CostPrice, @ListPrice, @UnitPrice, @SalePrice,
                   0, @SafetyStockQty, @ReorderPoint, @MaxStockQty,
                   @IsAllowBackorder, @ShelfLifeDays, @StartDate, @EndDate, @IsActive);",
                        new
                        {
                            dto.ProductId,
                            SpecCode = specCode,
                            SkuCode = "TEMP-" + Guid.NewGuid().ToString("N"),
                            Barcode = barcode,
                            sku.CostPrice,
                            sku.ListPrice,
                            sku.UnitPrice,
                            sku.SalePrice,
                            sku.SafetyStockQty,
                            sku.ReorderPoint,
                            sku.MaxStockQty,
                            sku.IsAllowBackorder,
                            sku.ShelfLifeDays,
                            sku.StartDate,
                            sku.EndDate,
                            sku.IsActive
                        }, tran);
                }

                // === 不論新增 / 修改，都用實際的 SkuId 產生正式的 SkuCode ===
                sku.SkuCode = GenerateSkuCode(dto.BrandCode, dto.ProductTypeCode, dto.ProductCode, sku.SkuId, specCode);

                // 庫存（StockQty）不在這裡寫：開頁到存檔之間訂單可能已扣庫存
                // 啟用狀態採用表單的勾選
                var updated = await conn.ExecuteAsync(
                    @"UPDATE PROD_ProductSku
                  SET SpecCode=@SpecCode, SkuCode=@SkuCode, Barcode=@Barcode,
                      CostPrice=@CostPrice, ListPrice=@ListPrice, UnitPrice=@UnitPrice, SalePrice=@SalePrice,
                      SafetyStockQty=@SafetyStockQty, ReorderPoint=@ReorderPoint, MaxStockQty=@MaxStockQty,
                      IsAllowBackorder=@IsAllowBackorder, ShelfLifeDays=@ShelfLifeDays, StartDate=@StartDate, EndDate=@EndDate, IsActive=@IsActive
                  WHERE SkuId=@SkuId AND ProductId=@ProductId",
                    new
                    {
                        SpecCode = specCode,
                        sku.SkuCode,
                        Barcode = barcode,
                        sku.CostPrice,
                        sku.ListPrice,
                        sku.UnitPrice,
                        sku.SalePrice,
                        sku.SafetyStockQty,
                        sku.ReorderPoint,
                        sku.MaxStockQty,
                        sku.IsAllowBackorder,
                        sku.ShelfLifeDays,
                        sku.StartDate,
                        sku.EndDate,
                        sku.IsActive,
                        sku.SkuId,
                        dto.ProductId
                    }, tran);

                if (updated == 0)
                    throw new UserFacingException($"第 {i + 1} 筆 SKU 的編號有誤，請重新整理後再存檔");
            }

            // 從畫面移除的 SKU 改成停用（訂單、評價仍參照它，不刪除）
            await conn.ExecuteAsync(
                @"UPDATE PROD_ProductSku SET IsActive = 0
                   WHERE ProductId = @ProductId AND IsActive = 1 AND SkuId NOT IN @KeepIds;",
                new { dto.ProductId, KeepIds = skus.Select(s => s.SkuId).ToList() }, tran);

            // 主要 SKU 是空的、不屬於這個商品或已停用時，改成第一個啟用的 SKU（前台列表的價格用它）
            await conn.ExecuteAsync(
                @"UPDATE p
                     SET MainSkuId = (SELECT TOP 1 s.SkuId FROM PROD_ProductSku s
                                       WHERE s.ProductId = p.ProductId
                                       ORDER BY s.IsActive DESC, s.SkuId)
                    FROM PROD_Product p
                   WHERE p.ProductId = @ProductId
                     AND NOT EXISTS (SELECT 1 FROM PROD_ProductSku s
                                      WHERE s.SkuId = p.MainSkuId AND s.ProductId = p.ProductId AND s.IsActive = 1);",
                new { dto.ProductId }, tran);

            // === 4. 規格群組、選項與 SKU 對應：比對後新增／修改／刪除，編號不再每次重建 ===
            var savedCfgIds = (await conn.QueryAsync<int>(
                "SELECT SpecificationConfigId FROM PROD_SpecificationConfig WHERE ProductId = @ProductId;",
                new { dto.ProductId }, tran)).ToHashSet();

            var savedOptions = (await conn.QueryAsync<(int OptionId, int ConfigId, string OptionName)>(
                @"SELECT o.SpecificationOptionId, o.SpecificationConfigId, o.OptionName
                    FROM PROD_SpecificationOption o
                    JOIN PROD_SpecificationConfig c ON c.SpecificationConfigId = o.SpecificationConfigId
                   WHERE c.ProductId = @ProductId;",
                new { dto.ProductId }, tran)).ToList();

            // SKU 與選項的對應先清掉，再依表單寫入
            await conn.ExecuteAsync(
                @"DELETE v FROM PROD_SkuSpecificationValue v
                    JOIN PROD_SpecificationOption o ON o.SpecificationOptionId = v.SpecificationOptionId
                    JOIN PROD_SpecificationConfig c ON c.SpecificationConfigId = o.SpecificationConfigId
                   WHERE c.ProductId = @ProductId;",
                new { dto.ProductId }, tran);

            var keptCfgIds = new HashSet<int>();
            var keptOptionIds = new HashSet<int>();
            var skuOptionPairs = new HashSet<(int SkuId, int OptionId)>();
            var specConfigs = dto.SpecConfigs ?? new();

            for (int j = 0; j < specConfigs.Count; j++)
            {
                var cfg = specConfigs[j];
                if (cfg == null || string.IsNullOrWhiteSpace(cfg.GroupName)) continue;
                var groupName = cfg.GroupName.Trim();

                int cfgId;
                if (cfg.SpecificationConfigId > 0
                    && savedCfgIds.Contains(cfg.SpecificationConfigId)
                    && !keptCfgIds.Contains(cfg.SpecificationConfigId))
                {
                    cfgId = cfg.SpecificationConfigId;
                    await conn.ExecuteAsync(
                        @"UPDATE PROD_SpecificationConfig SET GroupName = @GroupName, OrderSeq = @OrderSeq
                           WHERE SpecificationConfigId = @CfgId AND ProductId = @ProductId;",
                        new { GroupName = groupName, OrderSeq = j, CfgId = cfgId, dto.ProductId }, tran);
                }
                else
                {
                    cfgId = await conn.ExecuteScalarAsync<int>(
                        @"INSERT INTO PROD_SpecificationConfig (ProductId, GroupName, OrderSeq)
                          OUTPUT INSERTED.SpecificationConfigId
                          VALUES (@ProductId, @GroupName, @OrderSeq);",
                        new { dto.ProductId, GroupName = groupName, OrderSeq = j }, tran);
                }
                keptCfgIds.Add(cfgId);

                // 這個群組裡還沒被認領的既有選項
                var unclaimed = savedOptions.Where(o => o.ConfigId == cfgId && !keptOptionIds.Contains(o.OptionId)).ToList();
                var mappedSkuIds = new HashSet<int>();
                var options = cfg.SpecOptions ?? new();

                for (int i = 0; i < options.Count; i++)
                {
                    var opt = options[i];
                    if (opt == null || string.IsNullOrWhiteSpace(opt.OptionName)) continue;

                    // 對不到 SKU、或同一 SKU 在這個群組已經有值，就略過
                    var skuId = ResolveSpecSkuId(opt, i, skus, isNewSku, formSkuIds);
                    if (skuId == 0 || !mappedSkuIds.Add(skuId)) continue;

                    var optionName = opt.OptionName.Trim();

                    // 先用表單帶回的選項編號，其次同名的既有選項，都沒有才新增
                    var match = unclaimed.FirstOrDefault(o => o.OptionId == opt.SpecificationOptionId);
                    if (match.OptionId == 0)
                        match = unclaimed.FirstOrDefault(o => o.OptionName == optionName);

                    int optionId;
                    if (match.OptionId > 0)
                    {
                        optionId = match.OptionId;
                        unclaimed.Remove(match);
                        await conn.ExecuteAsync(
                            @"UPDATE PROD_SpecificationOption SET OptionName = @OptionName, OrderSeq = @OrderSeq
                               WHERE SpecificationOptionId = @OptionId AND SpecificationConfigId = @CfgId;",
                            new { OptionName = optionName, opt.OrderSeq, OptionId = optionId, CfgId = cfgId }, tran);
                    }
                    else
                    {
                        optionId = await conn.ExecuteScalarAsync<int>(
                            @"INSERT INTO PROD_SpecificationOption (SpecificationConfigId, OptionName, OrderSeq)
                              OUTPUT INSERTED.SpecificationOptionId
                              VALUES (@CfgId, @OptionName, @OrderSeq);",
                            new { CfgId = cfgId, OptionName = optionName, opt.OrderSeq }, tran);
                    }

                    keptOptionIds.Add(optionId);
                    skuOptionPairs.Add((skuId, optionId));
                }
            }

            if (skuOptionPairs.Count > 0)
            {
                await conn.ExecuteAsync(
                    @"INSERT INTO PROD_SkuSpecificationValue (SkuId, SpecificationOptionId)
                      VALUES (@SkuId, @OptionId);",
                    skuOptionPairs.Select(p => new { p.SkuId, p.OptionId }), tran);
            }

            // 表單上已經沒有的選項與群組才刪除
            await conn.ExecuteAsync(
                @"DELETE o FROM PROD_SpecificationOption o
                    JOIN PROD_SpecificationConfig c ON c.SpecificationConfigId = o.SpecificationConfigId
                   WHERE c.ProductId = @ProductId AND o.SpecificationOptionId NOT IN @KeptIds;",
                new { dto.ProductId, KeptIds = keptOptionIds.ToList() }, tran);

            await conn.ExecuteAsync(
                @"DELETE FROM PROD_SpecificationConfig
                   WHERE ProductId = @ProductId AND SpecificationConfigId NOT IN @KeptIds;",
                new { dto.ProductId, KeptIds = keptCfgIds.ToList() }, tran);
        }

        /// <summary>
        /// 規格值對應的 SKU：既有 SKU 用表單帶回的 SkuId；新 SKU 還沒有編號，用同一個索引位置的 SKU
        /// </summary>
        private static int ResolveSpecSkuId(ProdSpecificationOptionDto opt, int index,
            List<ProdProductSkuDto> skus, bool[] isNewSku, HashSet<int> formSkuIds)
        {
            if (opt.SkuId > 0)
                return formSkuIds.Contains(opt.SkuId) ? opt.SkuId : 0;

            return index < skus.Count && isNewSku[index] ? skus[index].SkuId : 0;
        }

        /// <summary>
        /// 取得 SKU Code
        /// </summary>
        /// <param name="brandCode"></param>
        /// <param name="productTypeCode"></param>
        /// <param name="productCode"></param>
        /// <param name="seqNo"></param>
        /// <param name="specCode"></param>
        /// <returns></returns>
        private string GenerateSkuCode(string brandCode, string productTypeCode, string productCode, int seqNo, string specCode)
        {
            return $"{brandCode ?? "BR"}-{productTypeCode ?? "PT"}-{productCode ?? "P"}-{seqNo:D4}-{specCode ?? "NA"}";
        }

        public async Task<IEnumerable<(int SkuId, string NewSkuCode)>> RefreshSkuCodesAsync(IDbConnection? conn = null, IDbTransaction? tran = null)
        {
            var disposeLocal = false;
            if (conn == null)
            {
                (conn, _, disposeLocal) = await DbConnectionHelper.GetConnectionAsync(_db, _factory);
            }

            // 直接更新所有 TEMP- 的 SKU
            var sqlUpdate = @"
                            ;WITH sku_seq AS (
                                SELECT
                                    s.SkuId,
                                    s.ProductId,
                                    s.SpecCode,
                                    p.ProductCode,
                                    b.BrandCode,
                                    tc.ProductTypeCode,
                                    ROW_NUMBER() OVER (PARTITION BY p.ProductId ORDER BY s.SkuId) AS SeqNo
                                FROM PROD_ProductSku s
                                JOIN PROD_Product p ON p.ProductId = s.ProductId
                                JOIN SUP_Brand b ON b.BrandId = p.BrandId
                                LEFT JOIN PROD_ProductType t ON t.ProductId = p.ProductId AND t.IsPrimary = 1
                                JOIN PROD_ProductTypeConfig tc ON tc.ProductTypeId = t.ProductTypeId
                                WHERE (s.SkuCode IS NULL OR s.SkuCode LIKE 'TEMP-%')
                            )
                            UPDATE s
                            SET s.SkuCode = CONCAT_WS('-', 
                                                q.BrandCode, 
                                                q.ProductTypeCode, 
                                                q.ProductCode, 
                                                RIGHT('0000' + CAST(q.SeqNo AS VARCHAR(4)), 4), 
                                                q.SpecCode
                                            )
                            FROM PROD_ProductSku s
                            JOIN sku_seq q ON s.SkuId = q.SkuId;
                        ";

            var affected = await conn.ExecuteAsync(sqlUpdate, null, tran);

            if (disposeLocal)
                conn.Dispose();

            return Array.Empty<(int, string)>(); // 沒有回傳新值，只回傳空集合
        }

        public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
        {
            var entity = _db.ProdProducts.Find(new object?[] { id }, ct);
            if (entity == null) return false;

            _db.ProdProducts.Remove(entity);
            await _db.SaveChangesAsync(ct);
            return true;
        }

        public async Task<PagedResult<ProdProductDto>> QueryAsync(ProductQuery query, CancellationToken ct = default)
        {
            // 例：分頁 + 條件（查詢仍走 Dapper）
            var sb = new System.Text.StringBuilder(@"
                    SELECT ProductId, BrandId, SeoId, ProductName, ShortDesc, FullDesc, IsPublished,
                           Weight, VolumeCubicMeter, VolumeUnit, Creator, CreatedDate, Reviser, RevisedDate
                    FROM   PROD_Product WITH (NOLOCK)
                    WHERE  1 = 1 ");

            var param = new DynamicParameters();

            if (!string.IsNullOrWhiteSpace(query.Keyword))
            {
                sb.Append(" AND ProductName LIKE @kw ");
                param.Add("kw", $"%{query.Keyword}%");
            }
            if (query.IsPublished.HasValue)
            {
                sb.Append(" AND IsPublished = @pub ");
                param.Add("pub", query.IsPublished);
            }

            sb.Append(" ORDER BY ProductId DESC OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY; ");
            param.Add("skip", (query.PageIndex - 1) * query.PageSize);
            param.Add("take", query.PageSize);

            const string sqlCount = @"SELECT COUNT(1) FROM PROD_Product WHERE 1=1
                                      /* 同條件…這裡可重用組裝或寫成 SP */";

            var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
            try
            {
                var list = await conn.QueryAsync<ProdProductDto>(
                    new CommandDefinition(sb.ToString(), param, tx, cancellationToken: ct));

                // 這裡示範：為了簡潔，直接再跑一次 Count（正式可抽共用）
                var total = await conn.ExecuteScalarAsync<int>(
                    new CommandDefinition(sqlCount, param, tx, cancellationToken: ct));

                return new PagedResult<ProdProductDto>
                {
                    Items = list.ToList(),
                    TotalCount = total,
					PageIndex = query.PageIndex,
                    PageSize = query.PageSize
                };
            }
            finally
            {
                if (needDispose) conn.Dispose();
            }
        }

        public async Task<IEnumerable<LoadBrandOptionDto>> LoadBrandOptionsAsync(CancellationToken ct = default)
        {
            const string sql = @"SELECT b.BrandId, b.BrandName, b.BrandCode,
                                b.SupplierId, s.SupplierName
                                FROM SUP_Brand b
                                JOIN SUP_Supplier s ON s.SupplierId = b.SupplierId";

            var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
            try
            {
                var cmd = new CommandDefinition(sql, tx, cancellationToken: ct);
                return conn.Query<LoadBrandOptionDto>(cmd);
            }
            finally
            {
                if (needDispose) conn.Dispose();
            }
        }

		public async Task<bool> GetByProductNameAsync(string name, int id, CancellationToken ct = default)
		{
			if (string.IsNullOrWhiteSpace(name))
				return false;

			return _db.ProdProducts
	                .AsNoTracking()
	                .Where(p => p.ProductName == name && p.ProductId != id).Count()>0;
		}

        /// <summary>
        /// 取得商品分類樹狀結構（含子分類）
        /// 用於前台 MegaMenu 或分類篩選
        /// </summary>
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
