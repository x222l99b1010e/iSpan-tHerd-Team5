using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Infra.Repository.ORD;

namespace tHerdBackend.Services.ORD
{
    public static class ORDModuleServiceCollectionExtensions
    {
        public static IServiceCollection AddORDModule(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.AddHttpClient();
            services.AddHttpContextAccessor();

            services.Configure<ECPayConfigDTO>(configuration.GetSection("ECPay:Payment"));
            services.Configure<OrderSettings>(configuration.GetSection("Orders"));
            services.AddScoped<IOrderAdminService, OrderAdminService>();
            services.AddScoped<IReturnAdminService, ReturnAdminService>();
            services.AddScoped<IOrderCalculationService, OrderCalculationService>();
            services.AddScoped<ITestOrderService, TestOrderService>();
            services.AddScoped<IECPayService, ECPayService>();
            services.AddScoped<IEcpayNotificationRepository, EcpayNotificationRepository>();
            services.AddScoped<IPaymentRepository, PaymentRepository>();

            return services;
        }
    }
}