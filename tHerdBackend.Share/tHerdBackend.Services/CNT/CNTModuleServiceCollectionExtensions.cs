using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Services.CNT.Payments;
using Microsoft.Extensions.Configuration;

namespace tHerdBackend.Services.CNT
{
	public static class CNTModuleServiceCollectionExtensions
	{
		public static IServiceCollection AddCNTModule(this IServiceCollection services, IConfiguration configuration)
		{
			// 前台
			services.AddScoped<ArticleService>();
			services.AddScoped<ArticlePurchaseService>();
			services.AddScoped<NutritionService>();
			services.Configure<LinePayOptions>(configuration.GetSection("LinePay"));
			services.AddHttpClient<LinePayClient>();

			// 後台
			services.AddScoped<IArticleAdminService, ArticleAdminService>();
			services.AddScoped<IArticleBlockAdminService, ArticleBlockAdminService>();
			services.AddScoped<IArticleScheduleAdminService, ArticleScheduleAdminService>();
			services.AddScoped<ITagAdminService, TagAdminService>();
			services.AddScoped<IFoodAdminService, FoodAdminService>();
			services.AddScoped<IAnalyteAdminService, AnalyteAdminService>();

			return services;
		}
	}
}
