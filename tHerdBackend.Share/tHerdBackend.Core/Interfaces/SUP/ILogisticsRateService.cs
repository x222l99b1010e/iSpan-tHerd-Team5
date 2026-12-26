namespace tHerdBackend.Core.Interfaces.SUP
{
	public interface ILogisticsRateService
	{
		/// <summary>
		/// 這個總重（公斤）要多少運費。物流商停用、太重或那一段運費停用時不能寄，Error 是給會員看的原因
		/// </summary>
		Task<(decimal Fee, string? Error)> GetFeeAsync(decimal totalKilograms, int logisticsId, CancellationToken ct = default);
	}
}
