using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Infra.Repositories.CS;
using tHerdBackend.Infra.Repositories.Interfaces.CS;
using tHerdBackend.Infra.Repository.CS;
using tHerdBackend.Infra.Repository.SYS;

namespace tHerdBackend.Services.CS
{
    public static class CSModuleServiceCollectionExtensions
    {
        public static IServiceCollection AddCSModule(this IServiceCollection services)
        {
			// Repository（Infra）
			services.AddScoped<IFaqRepository, FaqRepository>();
			services.AddScoped<ICsTicketRepository, CsTicketRepository>();
			services.AddScoped<IDashboardRepository, DashboardRepository>();
			// Service
			services.AddScoped<IFaqService, FaqService>();
			services.AddScoped<ICsTicketService, CsTicketService>();
			services.AddScoped<ICsTicketAdminService, CsTicketAdminService>();
			services.AddScoped<IFaqAdminService, FaqAdminService>();
			services.AddScoped<IFaqCategoryAdminService, FaqCategoryAdminService>();
			services.AddScoped<IDashboardService, DashboardService>();
			services.AddScoped<ISysAssetFileRepository, SysAssetFileRepository>();
			services.AddScoped<IChatService, ChatService>();
			return services;
        }
    }
}
