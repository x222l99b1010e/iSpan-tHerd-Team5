using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Infra.Repository.SUP;

namespace tHerdBackend.Services.SUP
{
    public static class SUPModuleServiceCollectionExtensions
    {
		public static IServiceCollection AddSUPModule(this IServiceCollection services)
		{
			services.AddScoped<ISupplierService, SupplierService>();

			services.AddScoped<IStockService, StockService>();
			services.AddScoped<IStockQueryService, StockQueryService>();

			services.AddScoped<ILogisticsAdminService, LogisticsAdminService>();
			services.AddScoped<ILogisticsRateService, LogisticsRateService>();

			services.AddScoped<BrandPageService>();
			services.AddScoped<IBrandAdminService, BrandAdminService>();
			services.AddScoped<IBrandLayoutService, BrandLayoutService>();

			services.AddScoped<IBrandCatalogRepository, BrandCatalogRepository>();

			return services;
        }
    }
}
