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

			services.AddScoped<ILogisticsService, LogisticsService>();
			services.AddScoped<ILogisticsAdminService, LogisticsAdminService>();
			services.AddScoped<ILogisticsRateService, LogisticsRateService>();

			services.AddScoped<IBrandService, BrandService>();
			services.AddScoped<IBrandAdminService, BrandAdminService>();
			services.AddScoped<IBrandLayoutService, BrandLayoutService>();
			services.AddScoped<IBrandLogoService, BrandLogoService>();
			services.AddScoped<IBrandAssetsService, BrandAssetsService>();
			services.AddScoped<IBrandFavoriteService, BrandFavoriteService>();

			// 註冊 Repository
			services.AddScoped<ILogisticsRepository, LogisticsRepository>();
			services.AddScoped<IShippingFeeRepository, ShippingFeeRepository>();

			services.AddScoped<IBrandRepository, BrandRepository>();
			services.AddScoped<IBrandAssetFileRepository, BrandAssetFileRepository>();
			services.AddScoped<IBrandAssetsRepository, BrandAssetsRepository>();
			services.AddScoped<IBrandFavoriteRepository, BrandFavoriteRepository>();

			services.AddScoped<ISysAssetFileService, SysAssetFileService>();

			services.AddHttpClient();

			// 註冊綠界物流服務
			services.AddScoped<IECPayLogisticsService, ECPayLogisticsService>();

			return services;
        }
    }
}
