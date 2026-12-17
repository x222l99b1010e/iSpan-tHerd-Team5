using Dapper;
using Microsoft.EntityFrameworkCore;
using System.Data;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Repository.PROD.Assemblers
{
    /// <summary>
    /// 商品組裝服務
    /// </summary>
    public class ProductAssembler
    {
        /// <summary>商品明細最多帶幾則評價（最新的）</summary>
        public const int MaxReviews = 500;

        private readonly tHerdDBContext _db;
        private readonly ISqlConnectionFactory _factory;

        public ProductAssembler(tHerdDBContext db, ISqlConnectionFactory factory)
        {
            _db = db;
            _factory = factory;
        }

        public async Task AssembleDetailsAsync(ProdProductDetailDto item, int? skuId, IDbConnection conn, IDbTransaction? tx, CancellationToken ct)
        {
            // 1. SEO
            var seo = await _db.SysSeoMeta.FirstOrDefaultAsync(s => 
            s.SeoId == item.SeoId && 
            s.RefTable == "Products" && 
            s.RefId == item.ProductId, ct);

            if (seo != null)
            {
                item.Seo = new ProdSeoConfigDto
                {
                    SeoId = seo.SeoId,
                    RefTable = seo.RefTable,
                    RefId = seo.RefId,
                    SeoSlug = seo.SeoSlug,
                    SeoTitle = seo.SeoTitle,
                    SeoDesc = seo.SeoDesc,
                    CreatedDate = seo.CreatedDate,
                    RevisedDate = seo.RevisedDate
                };
            }

            // 2. SKU
            var skus = await _db.ProdProductSkus.Include(s => s.SpecificationOptions)
                .Where(s => s.ProductId == item.ProductId).ToListAsync(ct);
            item.Skus = skus.Select(MapSku).ToList();

            if (skuId.HasValue) {
				item.Skus = item.Skus.Where(s => s.SkuId == skuId).ToList();
			}

			if (item.Skus?.Any() == true)
			{
				var main = item.Skus.FirstOrDefault(x => x.SkuId == item.MainSkuId)
						   ?? item.Skus.First();

				item.ListPrice = main.ListPrice;
				item.UnitPrice = main.UnitPrice;
				item.SalePrice = main.SalePrice;
			}

			// 3. 規格群組
			item.SpecConfigs = await BuildSpecConfigsAsync(item, _db);

            var configNames = item.SpecConfigs.Select(s => s.SpecificationConfigId);

			foreach (var s in item.Skus)
			{
				var optionNames = new List<string>();

				foreach (var c in configNames)
				{
					var config = item.SpecConfigs.FirstOrDefault(a => a.SpecificationConfigId == c);
					var option = config?.SpecOptions.FirstOrDefault(so => so.SkuId == s.SkuId);

					if (!string.IsNullOrWhiteSpace(option?.OptionName))
						optionNames.Add(option.OptionName);
				}

				s.OptionName = string.Join(" / ", optionNames);
			}

			// 4. 分類
			item.Types = await _db.ProdProductTypes
                .Where(t => t.ProductId == item.ProductId)
                .Select(t => new ProdProductTypeDto { ProductTypeId = t.ProductTypeId, ProductId = t.ProductId, IsPrimary = t.IsPrimary })
                .OrderByDescending(t => t.IsPrimary).ToListAsync(ct);

            // 5. 圖片
            const string imgSql = @"SELECT pi.ImageId, pi.ProductId, pi.SkuId, pi.ImgId, pi.IsMain, 
                                pi.OrderSeq, af.FileUrl, af.AltText,
                                af.Caption, af.Width, af.Height, af.FileKey, 
                                af.FileExt, af.IsExternal, af.MimeType, 
                                af.FileSizeBytes, af.CreatedDate
                                FROM PROD_ProductImage pi
                                JOIN SYS_AssetFile af ON pi.ImgId = af.FileId
                                WHERE pi.ProductId = @ProductId
                                ORDER BY pi.IsMain DESC, pi.OrderSeq ASC;";
            var imgCmd = new CommandDefinition(imgSql, new { item.ProductId }, tx, cancellationToken: ct);
            item.Images = conn.Query<ProductImageDto>(imgCmd).OrderByDescending(x => x.IsMain).ThenBy(x=>x.OrderSeq).ToList();

            if (item.Images != null) {
                item.ImageUrl = item.Images
                    .Where(x => x.IsMain)
                    .Select(x => x.FileUrl)
                    .FirstOrDefault()
                    ?? item.Images.Select(x => x.FileUrl).FirstOrDefault()
                    ?? "/images/no-image.png";
            }

            // 6️. 成分資訊
            const string ingredientSql = @"
                SELECT 
                    i.IngredientId,
                    i.IngredientName,
                    i.Alias,
                    i.Description,
                    pi.Percentage,
                    pi.Note
                FROM PROD_ProductIngredient AS pi
                INNER JOIN PROD_Ingredient AS i ON pi.IngredientId = i.IngredientId
                WHERE pi.ProductId = @ProductId
                ORDER BY i.IngredientName;";

            var ingCmd = new CommandDefinition(ingredientSql, new { item.ProductId }, tx, cancellationToken: ct);
            var ingredients = await conn.QueryAsync<ProductIngredientDto>(ingCmd);

            item.Ingredients = ingredients.ToList();

            // 7️. 商品屬性（Attributes）
            const string attrSql = @"
                SELECT 
                    pa.AttributeId,
                    a.AttributeName,
                    a.DataType,
                    pa.AttributeOptionId,
                    ao.OptionName,
                    pa.AttributeValue
                FROM PROD_ProductAttribute AS pa
                INNER JOIN PROD_Attribute AS a ON pa.AttributeId = a.AttributeId
                LEFT JOIN PROD_AttributeOption AS ao ON pa.AttributeOptionId = ao.AttributeOptionId
                WHERE pa.ProductId = @ProductId
                ORDER BY a.AttributeName;";

            var attrCmd = new CommandDefinition(attrSql, new { item.ProductId }, tx, cancellationToken: ct);
            var attrs = await conn.QueryAsync<ProductAttributeDto>(attrCmd);
            item.Attributes = attrs.ToList();

            // 8️. 商品評價（Reviews）：取最新的 MaxReviews 則（前台用全部評價算星等分布，見報告的討論項目）
            const string reviewSql = @"
                SELECT TOP (@MaxReviews)
                    r.ReviewId,
                    r.ProductId,
                    r.SkuId,
                    r.UserNumberId,
                    CONCAT(u.LastName,'',u.FirstName) UserName,
                    r.Rating,
                    r.Title,
                    r.Content,
                    r.CreatedDate,
                    r.IsApproved,
                    r.RevisedDate,
                    r.HelpfulCount,
                    r.UnhelpfulCount
                FROM PROD_ProductReview AS r
                INNER JOIN AspNetUsers AS u ON r.UserNumberId = u.UserNumberId
                WHERE r.ProductId = @ProductId AND r.IsApproved = 1
                ORDER BY r.CreatedDate DESC;";

            var reviewCmd = new CommandDefinition(reviewSql, new { item.ProductId, MaxReviews }, tx, cancellationToken: ct);
            var reviews = (await conn.QueryAsync<ProductReviewDto>(reviewCmd)).ToList();

            if (reviews.Any())
            {
                // 取得附圖
                const string reviewImgSql = @"
                    SELECT 
                        ri.ReviewImageId,
                        ri.ReviewId,
                        ri.ImgId,
                        af.FileUrl AS ImageUrl,
                        ri.OrderSeq
                    FROM PROD_ProductReviewImage AS ri
                    LEFT JOIN SYS_AssetFile AS af ON ri.ImgId = af.FileId
                    WHERE ri.ReviewId IN (
                        SELECT TOP (@MaxReviews) r.ReviewId
                          FROM PROD_ProductReview AS r
                          INNER JOIN AspNetUsers AS u ON r.UserNumberId = u.UserNumberId
                         WHERE r.ProductId = @ProductId AND r.IsApproved = 1
                         ORDER BY r.CreatedDate DESC)
                    ORDER BY ri.OrderSeq;";

                // 用子查詢取附圖，不把評價編號逐一當參數傳（避免超過 SQL Server 2100 個參數上限）
                var reviewImgs = await conn.QueryAsync<ProductReviewImageDto>(
                    new CommandDefinition(reviewImgSql, new { item.ProductId, MaxReviews }, tx, cancellationToken: ct));

                // 附圖歸屬回對應的 Review（先分組，避免每則評價都掃一次全部附圖）
                var imgsByReview = reviewImgs.ToLookup(i => i.ReviewId);
                foreach (var review in reviews)
                    review.Images = imgsByReview[review.ReviewId].ToList();
            }

            item.Reviews = reviews; // ✅ 加進 ProductDetailDto


            // 9️. 商品問與答（QA）
            const string qaSql = @"
                SELECT 
                    q.QuestionId,
                    q.ProductId,
                    q.UserNumberId,
                    uq.UserName AS QuestionUserName,
                    q.QuestionContent,
                    q.CreatedDate AS QuestionDate,
                    a.AnswerId,
                    a.AnswerContent,
                    a.CreatedDate AS AnswerDate,
                    ua.UserName AS AnswerUserName,
                    a.IsOfficial
                FROM PROD_ProductQuestion AS q
                INNER JOIN AspNetUsers AS uq ON q.UserNumberId = uq.UserNumberId
                LEFT JOIN PROD_ProductAnswer AS a ON a.QuestionId = q.QuestionId AND a.IsApproved = 1
                LEFT JOIN AspNetUsers AS ua ON a.UserNumberId = ua.UserNumberId
                WHERE q.ProductId = @ProductId AND q.IsApproved = 1
                ORDER BY q.CreatedDate DESC, a.CreatedDate ASC;";

            var qaCmd = new CommandDefinition(qaSql, new { item.ProductId }, tx, cancellationToken: ct);
            var qaResult = await conn.QueryAsync<ProductQAFlatDto>(qaCmd);

            // Group by 問題
            var questions = qaResult
                .GroupBy(q => new {
                    q.QuestionId,
                    q.QuestionUserName,
                    q.QuestionContent,
                    q.QuestionDate
                })
                .Select(g => new ProductQuestionDto
                {
                    QuestionId = g.Key.QuestionId,
                    UserName = g.Key.QuestionUserName,
                    QuestionContent = g.Key.QuestionContent,
                    CreatedDate = g.Key.QuestionDate,
                    Answers = g
                        .Where(x => x.AnswerId != null)
                        .Select(x => new ProductAnswerDto
                        {
                            AnswerId = x.AnswerId ?? 0,
                            UserName = x.AnswerUserName,
                            AnswerContent = x.AnswerContent,
                            IsOfficial = x.IsOfficial,
                            CreatedDate = x.AnswerDate ?? DateTime.MinValue
                        }).ToList()
                })
                .ToList();

            item.Questions = questions; // ✅ 加進 ProductDetailDto
        }

        private ProdProductSkuDto MapSku(ProdProductSku sku) => new()
        {
            SkuId = sku.SkuId,
            SpecCode = sku.SpecCode,
            SkuCode = sku.SkuCode,
            Barcode = sku.Barcode,
            CostPrice = sku.CostPrice,
            ListPrice = sku.ListPrice,
            UnitPrice = sku.UnitPrice,
            SalePrice = sku.SalePrice,
            StockQty = sku.StockQty,
            SafetyStockQty = sku.SafetyStockQty,
            ReorderPoint = sku.ReorderPoint,
            MaxStockQty = sku.MaxStockQty,
            IsAllowBackorder = sku.IsAllowBackorder,
            ShelfLifeDays = sku.ShelfLifeDays,
            StartDate = sku.StartDate,
            EndDate = sku.EndDate,
            IsActive = sku.IsActive,
            SpecValues = sku.SpecificationOptions.Select(o => new ProdSkuSpecificationValueDto
            {
                SkuId = sku.SkuId,
                SpecificationOptionId = o.SpecificationOptionId
            }).ToList()
        };

        private async Task<List<ProdSpecificationConfigDto>> BuildSpecConfigsAsync(ProdProductDetailDto item, tHerdDBContext db)
        {
            // 可直接複用先前 ProductSpecAssembler 實作
            return await ProductSpecAssembler.BuildSpecConfigsAsync(db, item.Skus);
        }
    }
}
