using tHerdBackend.Services.MKT;
using Microsoft.Extensions.DependencyInjection;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.USER
{
	public static class MemberAccountServiceCollectionExtensions
	{
		/// <summary>前台會員的登入、註冊、兩步驟驗證與個人資料；要先註冊 Identity</summary>
		public static IServiceCollection AddMemberAccounts(this IServiceCollection services)
		{
			services.AddSingleton<FrontSite>();
			services.AddSingleton<OneTimeTickets>();
			services.AddScoped<AccountMailer>();
			services.AddScoped<OfferMailer>();
			services.AddScoped<LockoutGuard>();
			services.AddScoped<TwoFactorService>();
			services.AddScoped<OwnPassword>();
			services.AddScoped<MemberAccountService>();
			services.AddScoped<MemberSignInService>();
			services.AddScoped<MemberProfileService>();
			services.AddScoped<MemberDeletionService>();
			return services;
		}
	}
}
