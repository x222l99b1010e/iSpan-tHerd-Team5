using Dapper;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Infra.Repository.Common;

namespace tHerdBackend.Infra.Repository.SUP
{
	public class BrandCatalogRepository : BaseRepository, IBrandCatalogRepository
	{
		// 品牌的 Logo 與品牌頁側邊圖沒有自己的欄位，是放在這兩個資料夾、用替代文字對應品牌名稱
		private const int LogoFolderId = 56;
		private const int SideImageFolderId = 8;

		private const string OtherLetters = "0-9";

		public BrandCatalogRepository(ISqlConnectionFactory factory, tHerdDBContext db) : base(factory, db)
		{
		}

		public Task<List<BrandCardDto>> GetFeaturedAsync(CancellationToken ct = default)
			=> _db.SupBrands.AsNoTracking()
				.Where(b => b.IsActive && b.IsFeatured && b.ProdProducts.Any(p => p.IsPublished))
				.OrderBy(b => b.BrandName)
				.Select(b => new BrandCardDto
				{
					BrandId = b.BrandId,
					BrandName = b.BrandName,
					LogoUrl = _db.SysAssetFiles
						.Where(f => f.FolderId == LogoFolderId && f.IsActive && !f.IsDeleted && f.AltText == b.BrandName)
						.OrderByDescending(f => f.CreatedDate).Select(f => f.FileUrl).FirstOrDefault()
				})
				.ToListAsync(ct);

		public async Task<List<BrandCardDto>> GetTopSellingAsync(int top, CancellationToken ct = default)
		{
			const string sql = $@"
SELECT TOP (@Top) b.BrandId, b.BrandName,
       (SELECT TOP (1) f.FileUrl FROM SYS_AssetFile f
         WHERE f.FolderId = @LogoFolderId AND f.IsActive = 1 AND f.IsDeleted = 0 AND f.AltText = b.BrandName
         ORDER BY f.CreatedDate DESC) AS LogoUrl
  FROM SUP_Brand b
  JOIN (SELECT p.BrandId, SUM(sold.RecentQty) AS RecentQty, SUM(sold.TotalQty) AS TotalQty
          FROM PROD_Product p
          JOIN ({SalesRanking.SoldByProduct}) sold ON sold.ProductId = p.ProductId
         WHERE p.IsPublished = 1
         GROUP BY p.BrandId) sales ON sales.BrandId = b.BrandId
 WHERE b.IsActive = 1
 ORDER BY sales.RecentQty DESC, sales.TotalQty DESC, b.BrandId;";

			var parameters = new DynamicParameters(SalesRanking.Parameters(TaiwanTime.Now));
			parameters.Add("Top", top);
			parameters.Add("LogoFolderId", LogoFolderId);

			var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
			try
			{
				return (await conn.QueryAsync<BrandCardDto>(new CommandDefinition(sql, parameters, tx, cancellationToken: ct))).ToList();
			}
			finally
			{
				if (needDispose) conn.Dispose();
			}
		}

		public async Task<List<BrandGroupDto>> GetGroupsAsync(CancellationToken ct = default)
		{
			var today = DateOnly.FromDateTime(TaiwanTime.Today);
			var brands = await _db.SupBrands.AsNoTracking()
				.Where(b => b.IsActive)
				.OrderBy(b => b.BrandName)
				.Select(b => new { b.BrandId, b.BrandName, b.DiscountRate, b.StartDate, b.EndDate })
				.ToListAsync(ct);
			return brands
				.GroupBy(b => LetterOf(b.BrandName), b => new BrandGroupItemDto(b.BrandId, b.BrandName,
					BrandDiscount.RunningRate(b.DiscountRate, b.StartDate, b.EndDate, today)))
				.OrderBy(g => g.Key == OtherLetters).ThenBy(g => g.Key, StringComparer.Ordinal)
				.Select(g => new BrandGroupDto(g.Key, g.ToList()))
				.ToList();
		}

		private static string LetterOf(string? name)
		{
			var first = char.ToUpperInvariant((name ?? "").TrimStart().FirstOrDefault());
			return char.IsAsciiLetterUpper(first) ? first.ToString() : OtherLetters;
		}

		public async Task<BrandPageDto?> GetPageAsync(int brandId, CancellationToken ct = default)
		{
			var brand = await _db.SupBrands.AsNoTracking()
				.Where(b => b.BrandId == brandId && b.IsActive)
				.Select(b => new
				{
					b.DiscountRate,
					b.StartDate,
					b.EndDate,
					Page = new BrandPageDto
					{
						BrandId = b.BrandId,
						BrandName = b.BrandName,
						BannerUrl = b.Img != null && b.Img.IsActive && !b.Img.IsDeleted ? b.Img.FileUrl : null,
						ProductCount = b.ProdProducts.Count(p => p.IsPublished),
						SoldQty = _db.OrdOrderItems.Where(i => i.Product.BrandId == b.BrandId && i.Order.PaymentStatus == PaymentStatuses.Paid).Sum(i => i.Qty),
						FavoriteCount = b.SupBrandFavorites.Count,
						SupplierName = b.Supplier.SupplierName
					}
				})
				.FirstOrDefaultAsync(ct);
			if (brand == null) return null;

			var page = brand.Page;
			page.DiscountRate = BrandDiscount.RunningRate(brand.DiscountRate, brand.StartDate, brand.EndDate, DateOnly.FromDateTime(TaiwanTime.Today));
			if (page.DiscountRate != null) page.DiscountEnd = brand.EndDate;

			page.Buttons = await GetButtonsAsync(brandId, ct);

			// 有些圖片的替代文字是從檔名來的，檔名不能有單引號，被換成了底線
			var altTexts = new[] { page.BrandName, page.BrandName.Replace('\'', '_') };
			page.SideImages = await _db.SysAssetFiles.AsNoTracking()
				.Where(f => f.FolderId == SideImageFolderId && f.IsActive && !f.IsDeleted && altTexts.Contains(f.AltText))
				.OrderBy(f => f.CreatedDate)
				.Select(f => f.FileUrl)
				.ToListAsync(ct);
			return page;
		}

		/// <summary>按下去是「這個品牌在這個分類的商品」，沒有商品的按鈕不列。商品掛在分類底下的小分類也算</summary>
		private async Task<List<BrandButtonDto>> GetButtonsAsync(int brandId, CancellationToken ct)
		{
			const string sql = @"
WITH Tree (ButtonTypeId, ProductTypeId, Depth) AS (
	SELECT ProductTypeId, ProductTypeId, 0 FROM SUP_BrandProductTypeFilter WHERE BrandId = @BrandId AND IsActive = 1
	UNION ALL
	SELECT t.ButtonTypeId, c.ProductTypeId, t.Depth + 1
	  FROM PROD_ProductTypeConfig c
	  JOIN Tree t ON c.ParentId = t.ProductTypeId
	 WHERE t.Depth < 10
)
SELECT f.ProductTypeId, f.ButtonText AS Text, t.ProductTypeCode AS Slug
  FROM SUP_BrandProductTypeFilter f
  JOIN PROD_ProductTypeConfig t ON t.ProductTypeId = f.ProductTypeId
 WHERE f.BrandId = @BrandId AND f.IsActive = 1 AND t.IsActive = 1
   AND EXISTS (SELECT 1 FROM Tree
                 JOIN PROD_ProductType pt ON pt.ProductTypeId = Tree.ProductTypeId
                 JOIN PROD_Product p ON p.ProductId = pt.ProductId
                WHERE Tree.ButtonTypeId = f.ProductTypeId AND p.BrandId = @BrandId AND p.IsPublished = 1)
 ORDER BY f.ButtonOrder, f.BrandProductTypeFilterId;";

			var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
			try
			{
				var buttons = (await conn.QueryAsync<BrandButtonDto>(new CommandDefinition(sql, new { BrandId = brandId }, tx, cancellationToken: ct))).ToList();
				foreach (var button in buttons) button.Slug = ProductTypeSlug.Of(button.Slug, button.ProductTypeId);
				return buttons;
			}
			finally
			{
				if (needDispose) conn.Dispose();
			}
		}
	}
}
