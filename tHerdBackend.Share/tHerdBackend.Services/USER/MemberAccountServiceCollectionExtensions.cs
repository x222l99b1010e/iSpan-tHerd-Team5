using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.USER
{
	public static class MemberAccountServiceCollectionExtensions
	{
		/// <summary>前台會員的登入、註冊與兩步驟驗證；要先註冊 Identity</summary>
		public static IServiceCollection AddMemberAccounts(this IServiceCollection services)
		{
			services.AddSingleton<FrontSite>();
			services.AddSingleton<OneTimeTickets>();
			services.AddScoped<AccountMailer>();
			services.AddScoped<LockoutGuard>();
			services.AddScoped<TwoFactorService>();
			services.AddScoped<MemberAccountService>();
			services.AddScoped<MemberSignInService>();
			return services;
		}
	}
}
