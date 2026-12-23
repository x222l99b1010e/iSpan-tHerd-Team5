using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Services.CNT;
using tHerdBackend.Services.Common.SYS;
using tHerdBackend.Services.CS;
using tHerdBackend.Services.MKT;
using tHerdBackend.Services.ORD;
using tHerdBackend.Services.PROD;
using tHerdBackend.Services.SUP;

namespace tHerdBackend.Composition
{
    public static class ServiceCollectionExtensions
    {
        /// <summary>註冊各模組的服務（後台與前台 API 共用）。只負責呼叫各模組的 AddXxxModule，不放業務規則</summary>
        public static IServiceCollection AddtHerdBackend(this IServiceCollection services, IConfiguration config)
        {
            services.AddSYSModule();
            services.AddPRODModule();
            services.AddORDModule(config);
            services.AddMKTModule();
            services.AddSUPModule();
            services.AddCNTModule(config);
            services.AddCSModule();
            return services;
        }
    }
}
