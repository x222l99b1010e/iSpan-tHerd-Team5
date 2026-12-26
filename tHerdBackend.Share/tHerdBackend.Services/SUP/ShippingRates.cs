using tHerdBackend.Core.DTOs.SUP.Logistics;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.SUP
{
	internal static class ShippingRates
	{
		/// <summary>停用的區間也要留著：重量落在裡面就是不能寄，拿掉的話會被算進下一段</summary>
		public static List<ShippingRateDto> ToShippingRates(this IEnumerable<SupLogisticsRate> rates)
			=> rates.OrderBy(r => r.WeightMin).Select(r => new ShippingRateDto(r.WeightMin, r.WeightMax, r.IsActive ? r.ShippingFee : null)).ToList();
	}
}
