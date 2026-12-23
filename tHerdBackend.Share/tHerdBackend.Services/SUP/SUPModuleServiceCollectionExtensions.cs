using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Infra.Repository.SUP;
using tHerdBackend.Services.Common.SYS;

namespace tHerdBackend.Services.SUP
{
    public static class SUPModuleServiceCollectionExtensions
    {
		public static IServiceCollection AddSUPModule(this IServiceCollection services)
		{
			services.AddAntiforgery();

			// 註冊 Service
			services.AddScoped<ISupplierService, SupplierService>();

			services.AddScoped<IStockService, StockService>();
			services.AddScoped<IStockQueryService, StockQueryService>();

			services.AddScoped<ILogisticsAdminService, LogisticsAdminService>();
			services.AddScoped<ILogisticsRateService, LogisticsRateService>();

			services.AddScoped<BrandPageService>();
			services.AddScoped<IBrandAdminService, BrandAdminService>();
			services.AddScoped<IBrandLayoutService, BrandLayoutService>();

			// 註冊 Repository
			services.AddScoped<IShippingFeeRepository, ShippingFeeRepository>();
			services.AddScoped<IBrandCatalogRepository, BrandCatalogRepository>();

			services.AddScoped<ISysAssetFileService, SysAssetFileService>();

			services.AddScoped<IECPayLogisticsService, ECPayLogisticsService>();

			return services;
        }
    }
}
