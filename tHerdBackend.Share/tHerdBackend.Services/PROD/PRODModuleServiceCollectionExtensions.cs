using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Interfaces.Products;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Infra.Repository.PROD;
using tHerdBackend.Infra.Repository.SYS;
using Microsoft.Extensions.DependencyInjection;

namespace tHerdBackend.Services.PROD
{
    public static class PRODModuleServiceCollectionExtensions
    {
        public static IServiceCollection AddPRODModule(this IServiceCollection services)
        {
            // 註冊 Service
            services.AddScoped<IProductService, ProductService>();
			services.AddScoped<ProductCatalogService>();
			services.AddScoped<ProductReactionService>();
			services.AddScoped<ProductReviewService>();
			services.AddScoped<IProductReviewAdminService, ProductReviewAdminService>();

			// 註冊 Repository (實作在 Infra)
			services.AddScoped<IProdProductRepository, ProdProductRepository>();
            services.AddScoped<IProductEditRepository, ProductEditRepository>();
            services.AddScoped<ISysCodeRepository, SysCodeRepository>();

			services.AddScoped<IShoppingCartRepository, ShoppingCartRepository>();
			services.AddScoped<IProductCatalogRepository, ProductCatalogRepository>();

            return services;
        }
    }
}
