using Dapper;
using tHerdBackend.Core.DTOs.SUP.Logistics;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Infra.Repository.SUP;

public class LogisticsRateService : ILogisticsRateService
{
	private readonly IShippingFeeRepository _repo;
	private readonly ISqlConnectionFactory _factory;
	private readonly tHerdDBContext _db;

	public LogisticsRateService(IShippingFeeRepository repo, ISqlConnectionFactory factory, tHerdDBContext db)
	{
		_repo = repo;
		_factory = factory;
		_db = db;
	}

	public async Task<(decimal Fee, string? Error)> GetFeeAsync(decimal totalKilograms, int logisticsId, CancellationToken ct = default)
	{
		var rate = await _repo.GetRateAsync(Math.Max(totalKilograms, 0), logisticsId, ct);
		if (rate is not { LogisticsIsActive: true }) return (0, "這種配送方式目前不能使用，請改選其他的");
		return rate.ShippingFee is { } fee ? (fee, null) : (0, "商品太重，這種配送方式不能寄送，請改選其他的或分次購買");
	}

	// 檢查物流商是否存在
	public async Task<bool> CheckLogisticsExistsAsync(int logisticsId)
	{
		return await _repo.LogisticsExistsAsync(logisticsId);
	}

	public async Task<List<LogisticsRateDto>> GetByLogisticsIdAsync(int logisticsId, CancellationToken ct = default)
	{
		var sql = @"
            SELECT LogisticsRateId, LogisticsId, WeightMin, WeightMax, ShippingFee, IsActive
            FROM SUP_LogisticsRate
            WHERE LogisticsId = @LogisticsId
			ORDER BY WeightMin ASC
        ";

		var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);

		try
		{
			var rates = await conn.QueryAsync<LogisticsRateDto>(sql, new { LogisticsId = logisticsId }, transaction: tx);
			return rates.ToList();
		}
		finally
		{
			if (needDispose) conn.Dispose();
		}
	}
}
