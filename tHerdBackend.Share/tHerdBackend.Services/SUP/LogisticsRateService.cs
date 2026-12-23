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

	// 單一品項一次最多數量、一張訂單最多品項數（防止異常大的輸入）
	private const int MaxQtyPerItem = 9999;
	private const int MaxItems = 200;

	public async Task<ShippingFeeDto.ShippingFeeResponseDto> CalculateShippingFeeAsync(
		ShippingFeeDto.ShippingFeeRequestDto req,
		CancellationToken ct = default)
	{
		if (req == null || req.SkuId <= 0 || req.Qty <= 0 || req.LogisticsId <= 0)
			return new ShippingFeeDto.ShippingFeeResponseDto { Success = false, Message = "參數有誤", Data = null };

		var result = await CalculateOrderShippingFeeAsync(new[] { (req.SkuId, req.Qty) }, req.LogisticsId, ct);
		if (!result.Success)
			return new ShippingFeeDto.ShippingFeeResponseDto { Success = false, Message = result.Message, Data = null };

		return new ShippingFeeDto.ShippingFeeResponseDto
		{
			Success = true,
			Message = "運算成功",
			Data = new { shippingFee = result.ShippingFee }
		};
	}

	public async Task<ShippingFeeDto.OrderShippingFeeResult> CalculateOrderShippingFeeAsync(
		IReadOnlyCollection<(int SkuId, int Qty)> items,
		int logisticsId,
		CancellationToken ct = default)
	{
		static ShippingFeeDto.OrderShippingFeeResult Fail(string msg) => new() { Success = false, Message = msg };

		if (items == null || items.Count == 0)
			return Fail("沒有商品");
		if (items.Count > MaxItems)
			return Fail($"一次最多計算 {MaxItems} 個品項");
		if (logisticsId <= 0)
			return Fail("物流商編號無效");
		if (items.Any(i => i.SkuId <= 0 || i.Qty <= 0 || i.Qty > MaxQtyPerItem))
			return Fail("商品或數量有誤");

		var skuIds = items.Select(i => i.SkuId).Distinct().ToList();
		var weights = await _repo.GetSkuWeightsAsync(skuIds, ct);
		if (skuIds.Any(id => !weights.ContainsKey(id)))
			return Fail("SKU 不存在或商品資料不存在");
		if (weights.Values.Any(w => w < 0))
			return Fail("商品重量資料有誤");

		var totalWeight = items.Sum(i => weights[i.SkuId] * i.Qty);

		var rate = await _repo.GetRateAsync(totalWeight, logisticsId, ct);
		if (rate == null)
			return Fail("找不到物流商");
		if (!rate.LogisticsIsActive)
			return Fail("物流商未啟用");
		if (rate.ShippingFee == null)
			return Fail("找不到符合條件的物流費率");

		return new ShippingFeeDto.OrderShippingFeeResult
		{
			Success = true,
			Message = "運算成功",
			TotalWeight = totalWeight,
			ShippingFee = rate.ShippingFee.Value
		};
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
