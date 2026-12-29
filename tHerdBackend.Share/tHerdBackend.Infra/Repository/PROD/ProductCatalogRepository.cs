using Dapper;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.DTOs.PROD.sup;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Infra.Repository.Common;
using tHerdBackend.Infra.Repository.PROD.Builders;

namespace tHerdBackend.Infra.Repository.PROD
{
	public class ProductCatalogRepository : BaseRepository, IProductCatalogRepository
	{
		/// <summary>商品頁最多帶幾則評價</summary>
		private const int MaxReviews = 500;

		/// <summary>屬性選了這個選項時，內容寫在 AttributeValue</summary>
		private const string CustomOption = "自訂值";

		public ProductCatalogRepository(ISqlConnectionFactory factory, tHerdDBContext db) : base(factory, db)
		{
		}

		public async Task<(List<ProductCardDto> Items, int Total)> SearchAsync(ProductSearchDto query, ProductScope scope, CancellationToken ct = default)
		{
			var sql = new ProductSearchSql(query, scope);
			var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
			try
			{
				using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql.Build(), sql.Parameters, tx, cancellationToken: ct));
				var items = (await multi.ReadAsync<ProductCardDto>()).ToList();
				var total = await multi.ReadSingleAsync<int>();
				await FillSaleInfoAsync(items, ct);
				return (items, total);
			}
			finally
			{
				if (needDispose) conn.Dispose();
			}
		}

		/// <summary>能不能買與品牌折扣。只有主規格一種可以買時，卡片才直接加入購物車，其他情況要選規格；每個規格都不能買才算售完</summary>
		private async Task FillSaleInfoAsync(List<ProductCardDto> cards, CancellationToken ct)
		{
			var productIds = cards.ConvertAll(c => c.ProductId);
			var skus = await _db.ProdProductSkus.AsNoTracking()
				.Where(s => productIds.Contains(s.ProductId))
				.SelectSaleInfo(TaiwanTime.Now)
				.ToListAsync(ct);
			var buyable = skus.Where(s => s.WhyNot(1) == null).ToLookup(s => s.ProductId, s => s.SkuId);
			var brandRates = skus.ToLookup(s => s.ProductId, s => s.BrandRate);
			foreach (var card in cards)
			{
				card.IsSoldOut = !buyable.Contains(card.ProductId);
				if (buyable[card.ProductId].Any(id => id != card.MainSkuId) || card.IsSoldOut) card.MainSkuId = 0;
				card.BrandDiscountRate = brandRates[card.ProductId].FirstOrDefault();
				card.DiscountedPrice = BrandPricing.DiscountedPrice(card.BillingPrice, card.BrandDiscountRate);
			}
		}

		public async Task<ProductDetailDto?> GetDetailAsync(int productId, CancellationToken ct = default)
		{
			var product = await _db.ProdProducts.AsNoTracking()
				.Where(p => p.ProductId == productId && p.IsPublished)
				.Select(p => new
				{
					p.MainSkuId,
					p.Brand.DiscountRate,
					p.Brand.StartDate,
					p.Brand.EndDate,
					Detail = new ProductDetailDto
					{
						ProductId = p.ProductId,
						ProductName = p.ProductName,
						ProductCode = p.ProductCode,
						BrandId = p.BrandId,
						BrandName = p.Brand.BrandName,
						Badge = p.Badge,
						BadgeName = _db.SysCodes.Where(c => c.ModuleId == ProductSearchSql.BadgeModule && c.CodeId == ProductSearchSql.BadgeCodeId && c.CodeNo == p.Badge).Select(c => c.CodeDesc).FirstOrDefault(),
						ShortDesc = p.ShortDesc,
						FullDesc = p.FullDesc,
						Weight = p.Weight,
						AvgRating = p.AvgRating ?? 0,
						ReviewCount = p.ReviewCount ?? 0
					}
				})
				.FirstOrDefaultAsync(ct);
			if (product == null) return null;

			var detail = product.Detail;
			detail.BrandDiscountRate = BrandDiscount.RunningRate(product.DiscountRate, product.StartDate, product.EndDate, DateOnly.FromDateTime(TaiwanTime.Today));
			if (detail.BrandDiscountRate != null)
			{
				detail.BrandDiscountStart = product.StartDate;
				detail.BrandDiscountEnd = product.EndDate;
			}

			detail.Skus = await GetSpecsAsync(productId, ct);
			detail.MainSkuId = (detail.Skus.FirstOrDefault(s => s.SkuId == product.MainSkuId && s.StockQty > 0)
				?? detail.Skus.FirstOrDefault(s => s.StockQty > 0)
				?? detail.Skus.FirstOrDefault())?.SkuId ?? 0;

			detail.Images = await _db.ProdProductImages.AsNoTracking()
				.Where(i => i.ProductId == productId && i.Img.IsActive && !i.Img.IsDeleted)
				.OrderByDescending(i => i.IsMain).ThenBy(i => i.OrderSeq).ThenBy(i => i.ImageId)
				.Select(i => new ProductPhotoDto { ImageId = i.ImageId, FileUrl = i.Img.FileUrl, AltText = i.Img.AltText })
				.ToListAsync(ct);
			detail.ImageUrl = detail.Images.FirstOrDefault()?.FileUrl;

			detail.Ingredients = await _db.ProdProductIngredients.AsNoTracking()
				.Where(i => i.ProductId == productId)
				.OrderBy(i => i.OrderSeq).ThenBy(i => i.Ingredient.IngredientName)
				.Select(i => new ProductIngredientDto
				{
					IngredientId = i.IngredientId,
					IngredientName = i.Ingredient.IngredientName,
					Alias = i.Ingredient.Alias,
					Amount = i.Percentage,
					Unit = i.Unit,
					Note = string.IsNullOrEmpty(i.Note) ? i.Ingredient.Description : i.Note
				})
				.ToListAsync(ct);

			detail.Attributes = await GetAttributesAsync(productId, ct);
			await FillReviewsAsync(detail, ct);
			return detail;
		}

		private async Task<List<ProductSpecDto>> GetSpecsAsync(int productId, CancellationToken ct)
		{
			var skus = _db.ProdProductSkus.AsNoTracking().Where(s => s.ProductId == productId);
			var sale = await skus.SelectSaleInfo(TaiwanTime.Now).ToListAsync(ct);
			var specs = await skus.SpecNamesAsync(ct);

			return sale.Where(s => s.IsOnSale).OrderBy(s => s.SkuId).Select(s => new ProductSpecDto
			{
				SkuId = s.SkuId,
				OptionName = specs[s.SkuId],
				BillingPrice = s.Price,
				ListPrice = s.ListPrice,
				DiscountedPrice = BrandPricing.DiscountedPrice(s.Price, s.BrandRate),
				StockQty = Math.Max(0, s.SellableQty)
			}).ToList();
		}

		private async Task<List<ProductAttributeDto>> GetAttributesAsync(int productId, CancellationToken ct)
		{
			var rows = await _db.ProdProductAttributes.AsNoTracking()
				.Where(a => a.ProductId == productId)
				.OrderBy(a => a.AttributeId).ThenBy(a => a.AttributeOption.OrderSeq)
				.Select(a => new { a.Attribute.AttributeName, a.AttributeOption.OptionName, a.AttributeValue })
				.ToListAsync(ct);
			return rows
				.Select(r => (r.AttributeName, Value: r.OptionName is null or "" or CustomOption ? r.AttributeValue : r.OptionName))
				.Where(r => !string.IsNullOrWhiteSpace(r.Value))
				.GroupBy(r => r.AttributeName)
				.Select(g => new ProductAttributeDto { Name = g.Key, Values = g.Select(r => r.Value).Distinct().ToList() })
				.ToList();
		}

		private async Task FillReviewsAsync(ProductDetailDto detail, CancellationToken ct)
		{
			var approved = _db.ProdProductReviews.AsNoTracking().Where(r => r.ProductId == detail.ProductId && r.IsApproved);
			var counts = await approved.GroupBy(r => r.Rating).Select(g => new { Rating = g.Key, Count = g.Count() }).ToListAsync(ct);
			foreach (var row in counts.Where(c => c.Rating is >= 1 and <= 5)) detail.RatingCounts[row.Rating - 1] = row.Count;

			// 有些評價的會員帳號已經不在，評價照樣列出來，則數才會和評價數一致
			var reviews = await approved
				.OrderByDescending(r => r.CreatedDate).ThenByDescending(r => r.ReviewId)
				.Take(MaxReviews)
				.Select(r => new
				{
					r.UserNumberId,
					Dto = new ProductReviewDto
					{
						ReviewId = r.ReviewId,
						Rating = r.Rating,
						Title = r.Title,
						Content = r.Content,
						CreatedDate = r.CreatedDate,
						Images = r.ProdProductReviewImages
							.Where(i => i.Img.IsActive && !i.Img.IsDeleted).OrderBy(i => i.OrderSeq).Select(i => i.Img.FileUrl).ToList()
					}
				})
				.ToListAsync(ct);
			var userIds = reviews.Select(r => r.UserNumberId).Distinct().ToList();
			var names = await _db.AspNetUsers.AsNoTracking()
				.Where(u => userIds.Contains(u.UserNumberId))
				.Select(u => new { u.UserNumberId, u.LastName, u.FirstName })
				.ToDictionaryAsync(u => u.UserNumberId, u => UserProfileRules.MaskName(u.LastName, u.FirstName), ct);

			foreach (var row in reviews) row.Dto.UserName = names.GetValueOrDefault(row.UserNumberId) ?? UserProfileRules.MaskName(null, null);
			detail.Reviews = reviews.Select(r => r.Dto).ToList();
		}

		public async Task<ProductCategoryDto?> GetCategoryAsync(int productTypeId, CancellationToken ct = default)
		{
			var rows = await _db.ProdProductTypeConfigs.AsNoTracking()
				.Where(t => t.IsActive)
				.OrderBy(t => t.OrderSeq).ThenBy(t => t.ProductTypeName)
				.Select(t => new { t.ProductTypeId, t.ParentId, t.ProductTypeCode, t.ProductTypeName, HasProducts = t.ProdProductTypes.Any(p => p.Product.IsPublished) })
				.ToListAsync(ct);
			var byParent = rows.Where(t => t.ParentId != null).ToLookup(t => t.ParentId!.Value);
			ProductCategoryDto? Find(int? id) => rows.Where(t => t.ProductTypeId == id).Select(t => new ProductCategoryDto
			{
				Id = t.ProductTypeId,
				Name = t.ProductTypeName,
				Slug = ProductTypeSlug.Of(t.ProductTypeCode, t.ProductTypeId)
			}).FirstOrDefault();

			// 商品可能只掛在更下層的分類；走過的不再走，分類互為上下層時才停得下來
			bool HasProducts(int id)
			{
				var (visited, waiting) = (new HashSet<int>(), new Stack<int>([id]));
				while (waiting.TryPop(out var current))
				{
					if (!visited.Add(current)) continue;
					if (rows.Exists(t => t.ProductTypeId == current && t.HasProducts)) return true;
					foreach (var child in byParent[current]) waiting.Push(child.ProductTypeId);
				}
				return false;
			}

			if (Find(productTypeId) is not { } category) return null;
			category.Parent = Find(rows.Find(t => t.ProductTypeId == productTypeId)!.ParentId);
			category.Children = byParent[productTypeId].Where(t => HasProducts(t.ProductTypeId)).Select(t => Find(t.ProductTypeId)!).ToList();
			return category;
		}

		public Task<List<SupBrandsDto>> GetBrandsAsync(CancellationToken ct = default)
			=> _db.SupBrands.AsNoTracking()
				.Where(b => b.IsActive && b.ProdProducts.Any(p => p.IsPublished))
				.OrderBy(b => b.BrandName)
				.Select(b => new SupBrandsDto { BrandId = b.BrandId, BrandName = b.BrandName, BrandCode = b.BrandCode })
				.ToListAsync(ct);

		public Task<List<AttributeWithOptionsDto>> GetFilterAttributesAsync(CancellationToken ct = default)
			=> _db.ProdAttributes.AsNoTracking()
				.Where(a => (a.DataType == "select" || a.DataType == "check")
					&& a.ProdAttributeOptions.Any(o => o.OptionName != CustomOption && o.ProdProductAttributes.Any(p => p.Product.IsPublished)))
				.OrderBy(a => a.AttributeId)
				.Select(a => new AttributeWithOptionsDto
				{
					AttributeId = a.AttributeId,
					AttributeName = a.AttributeName,
					DataType = a.DataType,
					Options = a.ProdAttributeOptions
						.Where(o => o.OptionName != CustomOption && o.ProdProductAttributes.Any(p => p.Product.IsPublished))
						.OrderBy(o => o.OrderSeq)
						.Select(o => new AttributeOptionDto { AttributeOptionId = o.AttributeOptionId, OptionName = o.OptionName, OptionValue = o.OptionValue, OrderSeq = o.OrderSeq })
						.ToList()
				})
				.ToListAsync(ct);
	}
}
