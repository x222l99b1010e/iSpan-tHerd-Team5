namespace tHerdBackend.Core.Interfaces.SUP
{
	public interface ILogisticsRateService
	{
		/// <summary>
		/// 這個總重（公斤）要多少運費。上限大於等於總重的級距裡取上限最小的一段，級距之間有空隙時算在下一段。
		/// 物流商停用或沒有費率時 Error 是給會員看的原因
		/// </summary>
		Task<(decimal Fee, string? Error)> GetFeeAsync(decimal totalKilograms, int logisticsId, CancellationToken ct = default);
	}
}
