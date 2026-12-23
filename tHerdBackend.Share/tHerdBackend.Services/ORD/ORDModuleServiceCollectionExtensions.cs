using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Interfaces.ORD;

namespace tHerdBackend.Services.ORD
{
	public static class ORDModuleServiceCollectionExtensions
	{
		public static IServiceCollection AddORDModule(this IServiceCollection services, IConfiguration configuration)
		{
			services.AddHttpContextAccessor();

			services.Configure<ECPayConfigDTO>(configuration.GetSection("ECPay:Payment"));
			services.Configure<OrderSettings>(configuration.GetSection("Orders"));
			services.AddScoped<IOrderAdminService, OrderAdminService>();
			services.AddScoped<IReturnAdminService, ReturnAdminService>();
			services.AddScoped<IMemberOrderService, MemberOrderService>();
			services.AddScoped<IOrderCalculationService, OrderCalculationService>();
			services.AddScoped<ShippingOptionsService>();
			services.AddScoped<OrderPlacer>();
			services.AddScoped<ITestOrderService, TestOrderService>();
			services.AddScoped<ICartService, CartService>();
			services.AddScoped<IECPayService, ECPayService>();
			services.AddScoped<IOrderPaymentService, OrderPaymentService>();

			return services;
		}
	}
}
