using tHerdBackend.Core.DTOs.SUP.Logistics;

public interface ILogisticsRateService
{
	/// <summary>
	/// 檢查物流商是否存在
	/// </summary>
	Task<bool> CheckLogisticsExistsAsync(int logisticsId);


	/// <summary>
	/// 計算運費
	/// </summary>
	Task<ShippingFeeDto.ShippingFeeResponseDto> CalculateShippingFeeAsync(
		ShippingFeeDto.ShippingFeeRequestDto req,
		CancellationToken ct = default);

	/// <summary>
	/// 訂單運費：每個品項的商品重量 × 數量加總後，依物流商費率區間計算。
	/// 參數不合法、SKU 不存在、物流商停用或沒有費率時 Success = false。
	/// </summary>
	Task<ShippingFeeDto.OrderShippingFeeResult> CalculateOrderShippingFeeAsync(
		IReadOnlyCollection<(int SkuId, int Qty)> items,
		int logisticsId,
		CancellationToken ct = default);

	/// <summary>
	/// 依物流商ID取得所有運費率
	/// </summary>
	Task<List<LogisticsRateDto>> GetByLogisticsIdAsync(
		int logisticsId,
		CancellationToken ct = default);
}



