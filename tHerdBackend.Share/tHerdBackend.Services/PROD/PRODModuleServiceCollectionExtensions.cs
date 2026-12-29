using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Interfaces.Products;
using tHerdBackend.Infra.Repository.PROD;
using Microsoft.Extensions.DependencyInjection;

namespace tHerdBackend.Services.PROD
{
    public static class PRODModuleServiceCollectionExtensions
    {
        public static IServiceCollection AddPRODModule(this IServiceCollection services)
        {
            services.AddScoped<IProductService, ProductService>();
			services.AddScoped<ProductCatalogService>();
			services.AddScoped<ProductReactionService>();
			services.AddScoped<ProductReviewService>();
			services.AddScoped<IProductReviewAdminService, ProductReviewAdminService>();

			services.AddScoped<IProdProductRepository, ProdProductRepository>();
            services.AddScoped<IProductEditRepository, ProductEditRepository>();
			services.AddScoped<IShoppingCartRepository, ShoppingCartRepository>();
			services.AddScoped<IProductCatalogRepository, ProductCatalogRepository>();

            return services;
        }
    }
}
