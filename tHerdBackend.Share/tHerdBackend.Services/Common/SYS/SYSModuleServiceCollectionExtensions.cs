using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Infra.Repository.SYS;
using Microsoft.Extensions.DependencyInjection;

namespace tHerdBackend.Services.Common.SYS
{
    public static class SYSModuleServiceCollectionExtensions
    {
        public static IServiceCollection AddSYSModule(this IServiceCollection services)
        {
            services.AddMemoryCache();

            services.AddScoped<ISysAssetFileService, SysAssetFileService>();

            services.AddScoped<ISysProgramConfigRepository, SysProgramConfigRepository>();
            services.AddScoped<ISysAssetFileRepository, SysAssetFileRepository>();
            services.AddScoped<ISysCodeRepository, SysCodeRepository>();

            return services;
        }
    }
}
