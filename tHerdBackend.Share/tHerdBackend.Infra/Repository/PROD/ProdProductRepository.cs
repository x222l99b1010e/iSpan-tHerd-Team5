using Dapper;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Core.Interfaces.Products;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Infra.Repository.Common;
using tHerdBackend.Infra.Repository.PROD.Builders;

namespace tHerdBackend.Infra.Repository.PROD
{
	/// <summary>後台商品清單。編輯頁的讀寫見 <see cref="ProductEditRepository"/>，前台見 <see cref="ProductCatalogRepository"/></summary>
	public class ProdProductRepository : BaseRepository, IProdProductRepository
	{
		public ProdProductRepository(ISqlConnectionFactory factory, tHerdDBContext db) : base(factory, db)
		{
		}

		/// <summary>
		/// 後台商品清單。
		/// 分類不直接 JOIN：一個商品可有多個分類，JOIN 後同一商品會變多列，一頁顯示的商品數就會比每頁筆數少。
		/// </summary>
		public async Task<(int Total, int Filtered, IEnumerable<ProdProductDto> Rows)> GetAllAsync(
			ProductFilterQueryDto query, CancellationToken ct = default)
		{
			const string from = @"
                  FROM PROD_Product p
                  JOIN SUP_Brand s ON s.BrandId = p.BrandId
                  LEFT JOIN SUP_Supplier su ON su.SupplierId = s.SupplierId";
			var where = ProductQueryBuilder.BuildWhere(query);

			var sql = $@"
                SELECT p.ProductId, p.ProductName, p.ProductCode, s.BrandName, su.SupplierName,
                       p.IsPublished, p.CreatedDate, CONCAT(u.LastName, u.FirstName) AS CreatorName, tc.ProductTypeName
                {from}
                  LEFT JOIN AspNetUsers u ON u.UserNumberId = p.Creator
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

                SELECT COUNT(*) {from} {where};
                SELECT COUNT(*) {from};";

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
				var filtered = await multi.ReadSingleAsync<int>();
				var total = await multi.ReadSingleAsync<int>();

				return (total, filtered, list);
			}
			finally
			{
				if (needDispose) conn.Dispose();
			}
		}
	}
}
