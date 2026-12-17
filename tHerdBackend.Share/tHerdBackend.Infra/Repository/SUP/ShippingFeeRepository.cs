using Dapper;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Repository.SUP
{
	public class ShippingFeeRepository : IShippingFeeRepository
	{
		private readonly ISqlConnectionFactory _factory;
		private readonly tHerdDBContext _db;

		public ShippingFeeRepository(ISqlConnectionFactory factory, tHerdDBContext db)
		{
			_factory = factory;
			_db = db;
		}

		public async Task<ShippingRateLookup?> GetRateAsync(decimal totalWeight, int logisticsId, CancellationToken ct = default)
		{
			const string sql = @"
                SELECT l.IsActive AS LogisticsIsActive, r.ShippingFee
                FROM SUP_Logistics l
                OUTER APPLY (
                    SELECT TOP (1) rr.ShippingFee
                    FROM SUP_LogisticsRate rr
                    WHERE rr.LogisticsId = l.LogisticsId
                      AND rr.IsActive = 1
                      AND (rr.WeightMax IS NULL OR rr.WeightMax >= @TotalWeight)
                    ORDER BY CASE WHEN rr.WeightMax IS NULL THEN 1 ELSE 0 END, rr.WeightMax, rr.WeightMin
                ) r
                WHERE l.LogisticsId = @LogisticsId";

			var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
			try
			{
				return await conn.QueryFirstOrDefaultAsync<ShippingRateLookup>(
					new CommandDefinition(sql, new { TotalWeight = totalWeight, LogisticsId = logisticsId }, tx, cancellationToken: ct));
			}
			finally
			{
				if (needDispose) conn.Dispose();
			}
		}

		public async Task<Dictionary<int, decimal>> GetSkuWeightsAsync(IReadOnlyCollection<int> skuIds, CancellationToken ct = default)
		{
			if (skuIds.Count == 0)
				return new Dictionary<int, decimal>();

			const string sql = @"
                SELECT s.SkuId, p.Weight
                FROM PROD_ProductSku s
                JOIN PROD_Product p ON s.ProductId = p.ProductId
                WHERE s.SkuId IN @SkuIds";

			var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
			try
			{
				var rows = await conn.QueryAsync<(int SkuId, decimal Weight)>(
					new CommandDefinition(sql, new { SkuIds = skuIds }, tx, cancellationToken: ct));
				return rows.ToDictionary(r => r.SkuId, r => r.Weight);
			}
			finally
			{
				if (needDispose) conn.Dispose();
			}
		}

		public async Task<bool> LogisticsExistsAsync(int logisticsId, CancellationToken ct = default)
		{
			using var conn = _factory.Create();

			const string sql = "SELECT COUNT(1) FROM SUP_Logistics WHERE LogisticsId = @LogisticsId";
			var count = await conn.ExecuteScalarAsync<int>(sql, new { LogisticsId = logisticsId });

			return count > 0;
		}
	}
}
