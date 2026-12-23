using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Infra.Repositories.CS;

namespace tHerdBackend.Services.CS
{
    public static class CSModuleServiceCollectionExtensions
    {
        public static IServiceCollection AddCSModule(this IServiceCollection services)
        {
			// 前台
			services.AddScoped<FaqService>();
			services.AddScoped<TicketService>();
			services.AddScoped<ChatSessionService>();

			// 後台
			services.AddScoped<IDashboardRepository, DashboardRepository>();
			services.AddScoped<ICsTicketAdminService, CsTicketAdminService>();
			services.AddScoped<IFaqAdminService, FaqAdminService>();
			services.AddScoped<IFaqCategoryAdminService, FaqCategoryAdminService>();
			services.AddScoped<IDashboardService, DashboardService>();

			return services;
        }
    }
}
