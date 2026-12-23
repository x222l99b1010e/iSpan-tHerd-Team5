using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Infra.Repository.MKT;
using tHerdBackend.Infra.Services.MKT;

namespace tHerdBackend.Services.MKT
{
    public static class MKTModuleServiceCollectionExtensions
    {
        public static IServiceCollection AddMKTModule(this IServiceCollection services)
        {
            services.AddScoped<ICampaignService, CampaignService>();

            services.AddScoped<ICampaignAdminService, CampaignAdminService>();
            services.AddScoped<ICouponAdminService, CouponAdminService>();
            services.AddScoped<IAdAdminService, AdAdminService>();

            services.AddScoped<IMktCouponService, MktCouponService>();
            services.AddScoped<MktGameRecordRepository>();
            services.AddScoped<IMktGameRecordService, MktGameRecordService>();
            services.AddScoped<IMktPromotionService, MktPromotionService>();
            return services;
        }

    }
}
