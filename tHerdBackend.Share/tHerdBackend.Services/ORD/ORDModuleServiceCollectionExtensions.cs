using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Services.USER;

namespace tHerdBackend.Services.ORD
{
	public static class ORDModuleServiceCollectionExtensions
	{
		public static IServiceCollection AddORDModule(this IServiceCollection services, IConfiguration configuration)
		{
			services.AddHttpContextAccessor();

			services.Configure<ECPayConfigDTO>(configuration.GetSection("ECPay:Payment"));
			services.AddOptions<OrderSettings>().Bind(configuration.GetSection("Orders"))
				.ValidateOnStart();
			services.AddScoped<MemberRankService>(); // 訂單完成與退款時重算會員等級
			services.AddScoped<IOrderAdminService, OrderAdminService>();
			services.AddScoped<IReturnAdminService, ReturnAdminService>();
			services.AddScoped<IMemberOrderService, MemberOrderService>();
			services.AddScoped<IOrderCalculationService, OrderCalculationService>();
			services.AddScoped<ShippingOptionsService>();
			services.AddScoped<OrderPlacer>();
			services.AddScoped<ITestOrderService, TestOrderService>();
			services.AddScoped<ICartService, CartService>();
			services.AddHttpClient<IECPayService, ECPayService>();
			services.AddScoped<IOrderPaymentService, OrderPaymentService>();

			return services;
		}
	}
}
