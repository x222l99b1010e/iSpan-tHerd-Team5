using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Core.Interfaces.USER;

namespace tHerdBackend.Services.USER
{
	public static class UserAdminServiceCollectionExtensions
	{
		/// <summary>後台的帳號與權限管理；要先註冊 Identity 與 ICurrentUser，前台 API 不使用</summary>
		public static IServiceCollection AddUserAdmin(this IServiceCollection services)
		{
			services.AddScoped<ModuleAccessService>();
			services.AddScoped<AccountEditor>();
			services.AddScoped<AccountMailer>();
			services.AddScoped<LockoutGuard>();
			services.AddScoped<TwoFactorService>();
			services.AddScoped<OwnPassword>();
			services.AddScoped<IStaffAdminService, StaffAdminService>();
			services.AddScoped<IMemberAdminService, MemberAdminService>();
			services.AddScoped<IRoleAdminService, RoleAdminService>();
			services.AddScoped<IMyAccountService, MyAccountService>();
			return services;
		}
	}
}
