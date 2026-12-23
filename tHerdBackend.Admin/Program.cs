using CloudinaryDotNet;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using tHerdBackend.Admin.Infrastructure;
using tHerdBackend.Admin.Infrastructure.Auth;
using tHerdBackend.Composition;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.CS.Rcl.Areas.CS.Controllers;
using tHerdBackend.Infra;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.USER;
using tHerdBackend.UIKit.Rcl;
using tHerdBackend.USER.Rcl.Services;

namespace tHerdBackend.Admin
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // 帳號（Identity）與業務資料各用一個連線字串，缺一個都不啟動，免得第一次查資料才出錯
            var identityConnection = RequireConnectionString(builder.Configuration, "DefaultConnection");
            var dataConnection = RequireConnectionString(builder.Configuration, "THerdDB");

            builder.Services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(identityConnection, sql =>
                    sql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName)));
            if (builder.Environment.IsDevelopment())
                builder.Services.AddDatabaseDeveloperPageExceptionFilter();

			builder.Services.AddDefaultIdentity<ApplicationUser>(options => { options.SignIn.RequireConfirmedAccount = true; options.SignIn.RequireConfirmedEmail = false; })
				.AddRoles<ApplicationRole>()
				.AddEntityFrameworkStores<ApplicationDbContext>()
				.AddSignInManager<StaffSignInManager>()
				.AddDefaultTokenProviders()
				.AddErrorDescriber<ChineseIdentityErrorDescriber>();


			// 電子郵件服務
			builder.Services.AddTransient<IEmailSender, SmtpEmailSender>();

			builder.Services.AddMemoryCache();

			// 背景服務：執行到期的文章排程、取消超過期限沒有付款的訂單
			builder.Services.AddHostedService<tHerdBackend.Services.CNT.ArticleScheduleWorker>();
			builder.Services.AddHostedService<tHerdBackend.Services.ORD.UnpaidOrderWorker>();

            // 註冊資料存取 (Infrastructure: Dapper + EF Core)
            builder.Services.AddFlexInfra(dataConnection);

            // 註冊方案級服務 (Composition: 各模組的 Service + Repository)
            builder.Services.AddtHerdBackend(builder.Configuration);

			builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("SmtpSettings"));

			builder.Services.Configure<IdentityOptions>(options =>
			{
				options.Password.RequireDigit = true;
				options.Password.RequireLowercase = true;
				options.Password.RequireNonAlphanumeric = true;
				options.Password.RequireUppercase = true;
				options.Password.RequiredLength = 8;
				options.Password.RequiredUniqueChars = 1;

				options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
				options.Lockout.MaxFailedAccessAttempts = 3;
				options.Lockout.AllowedForNewUsers = true;

				options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
				options.User.RequireUniqueEmail = true;
				options.SignIn.RequireConfirmedEmail = false;
			});
			builder.Services.ConfigureApplicationCookie(options =>
			{
				options.Cookie.HttpOnly = true;
				options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
				// 前台用 JWT、不會呼叫後台；用 Lax 讓別的網站送來的 POST 不會帶上後台登入狀態
				options.Cookie.SameSite = SameSiteMode.Lax;
				options.ExpireTimeSpan = TimeSpan.FromDays(14);
				options.LoginPath = "/Identity/Account/AdminLogin";
				options.AccessDeniedPath = "/Identity/Account/AccessDenied";
				options.SlidingExpiration = true;
			});

			// 停用、改角色、改密碼時會更新 SecurityStamp；每分鐘比對一次，讓已登入的 cookie 盡快失效（預設 30 分鐘）
			builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));
			// 停用帳號或改密碼時撤銷該帳號在前台的 refresh token（員工與會員共用帳號）
			builder.Services.AddScoped<tHerdBackend.Core.Abstractions.Security.IRefreshTokenService, tHerdBackend.Services.Common.Auth.RefreshTokenService>();
			// 後台即時客服頁向前台 API 的聊天室 Hub 連線時，用登入員工身分簽 JWT（需設定與前台 API 相同的 Jwt）
			builder.Services.AddScoped<tHerdBackend.Core.Abstractions.Security.IJwtTokenService, tHerdBackend.Services.Common.Auth.JwtTokenService>();

			// 使用自訂的 ClaimsPrincipalFactory 來加入額外的 Claims
			builder.Services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, AppClaimsPrincipalFactory>();
			builder.Services.AddHttpContextAccessor();
			builder.Services.AddScoped<ICurrentUser, CurrentUser>();
			builder.Services.AddUserAdmin();
			builder.Services.AddScoped<PasswordResetLink>();
			AddKeyStorage(builder);

            var account = new Account(
                builder.Configuration["CloudinarySettings:CloudName"],
                builder.Configuration["CloudinarySettings:ApiKey"],
                builder.Configuration["CloudinarySettings:ApiSecret"]
            );

            var cloudinary = new Cloudinary(account) { Api = { Secure = true } };
            builder.Services.AddSingleton(cloudinary);

			// 全站預設需要員工身分：已登入，且至少有一個會員以外的角色（前後台共用帳號，會員不能進後台）
			var mvc = builder.Services.AddControllersWithViews(options =>
			{
				var policy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
					.RequireAssertion(ctx => RoleNames.IsStaff(ctx.User.FindAll(ClaimTypes.Role).Select(r => r.Value)))
					.Build();
				options.Filters.Add(new AuthorizeFilter(policy));
				// 進模組要有該模組的權限（角色與權限頁的設定）；超級管理員不受限
				options.Filters.Add<ModuleAccessFilter>();
				options.Filters.Add<UserFacingExceptionFilter>();
				// 讓 DataTables 用 GET 送來的 order[0][column]、search[value] 能繫結到 DataTableRequest
				options.ValueProviderFactories.Add(new Microsoft.AspNetCore.Mvc.ModelBinding.JQueryQueryStringValueProviderFactory());
				// 全站寫入動作驗防偽 token（開發規範 3.1）。表單由 tag helper 帶欄位，AJAX／fetch 由 admin-common.js 帶標頭
				options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
				UseChineseBindingMessages(options.ModelBindingMessageProvider);
			}).AddApplicationPart(typeof(UiKitRclMarker).Assembly)
			  .AddApplicationPart(typeof(DashboardController).Assembly);

			// 不用登入就能開的帳號頁
			builder.Services.AddRazorPages(options =>
			{
				options.Conventions.AllowAnonymousToAreaPage("Identity", "/Account/AdminLogin");
				options.Conventions.AllowAnonymousToAreaPage("Identity", "/Account/ForgotPassword");
				options.Conventions.AllowAnonymousToAreaPage("Identity", "/Account/ResetPassword");
				// 沒有後台權限的帳號（例如會員）也要能登出
				options.Conventions.AllowAnonymousToAreaPage("Identity", "/Account/Logout");

				// 後台不開放的內建頁面：帳號由管理者建立（Email 直接視為已驗證）；個人資料、信箱、密碼在「個人資料」頁維護。
				// 這些頁面由 Identity 套件提供，專案裡沒有檔案，所以一定要留在這份清單
				var closedPages = new (string Page, string Target)[]
				{
					("/Account/Login", "/Identity/Account/AdminLogin"),
					("/Account/ExternalLogin", "/Identity/Account/AdminLogin"),
					("/Account/ConfirmEmail", "/Identity/Account/AdminLogin"),
					("/Account/ConfirmEmailChange", "/Identity/Account/AdminLogin"),
					("/Account/ResendEmailConfirmation", "/Identity/Account/AdminLogin"),
					("/Account/Register", "/Identity/Account/AdminLogin"),
					("/Account/RegisterConfirmation", "/Identity/Account/AdminLogin"),
					("/Account/Manage/Index", "/USER/Me/Index"),
					("/Account/Manage/Email", "/USER/Me/Index"),
					("/Account/Manage/ChangePassword", "/USER/Me/Index"),
					("/Account/Manage/SetPassword", "/USER/Me/Index"),
					("/Account/Manage/ExternalLogins", "/USER/Me/Index"),
					("/Account/Manage/PersonalData", "/USER/Me/Index"),
					("/Account/Manage/DownloadPersonalData", "/USER/Me/Index"),
					// 自行刪除帳號沒有任何保護（唯一的超級管理員也能刪掉自己）
					("/Account/Manage/DeletePersonalData", "/USER/Me/Index"),
				};
				foreach (var (page, target) in closedPages)
				{
					options.Conventions.AddAreaPageApplicationModelConvention("Identity", page,
						model => model.Filters.Add(new ClosedPageFilter(target)));
				}
			});

			var app = builder.Build();

			if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();
            }
            else
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();

            // 直接用瀏覽器開的網址找不到內容時，顯示「找不到網頁」而不是空白頁；AJAX 與 API 維持原本的回應
            app.UseWhen(
                context => HttpMethods.IsGet(context.Request.Method)
                    && context.Request.Headers.Accept.ToString().Contains("text/html"),
                pages => pages.UseStatusCodePagesWithReExecute("/404"));

            app.UseRouting();

			app.UseAuthentication();

			app.UseAuthorization();

            // 讓屬性路由（含 API）生效
            app.MapControllers();

            app.MapControllerRoute(
            name: "areas",
            pattern: "{area=CS}/{controller=Dashboard}/{action=Index}/{id?}");

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}");
            app.MapRazorPages();

			await IdentitySeeder.SeedAsync(app.Services, app.Configuration);

			app.Run();
        }

        private static string RequireConnectionString(IConfiguration config, string name)
            => config.GetConnectionString(name)
                ?? throw new InvalidOperationException($"設定缺少連線字串 ConnectionStrings:{name}");

        /// <summary>表單送來的值轉不成欄位型別時的訊息（例如數字欄填了文字），預設是英文</summary>
        private static void UseChineseBindingMessages(DefaultModelBindingMessageProvider messages)
        {
            messages.SetValueMustBeANumberAccessor(field => $"{field}請填數字");
            messages.SetNonPropertyValueMustBeANumberAccessor(() => "請填數字");
            messages.SetValueMustNotBeNullAccessor(_ => "有欄位沒有填");
            messages.SetValueIsInvalidAccessor(value => $"「{value}」格式不正確");
            messages.SetAttemptedValueIsInvalidAccessor((value, field) => $"{field}的內容「{value}」格式不正確");
            messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"「{value}」格式不正確");
            messages.SetUnknownValueIsInvalidAccessor(field => $"{field}的內容格式不正確");
            messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "內容格式不正確");
            messages.SetMissingBindRequiredValueAccessor(field => $"缺少{field}");
            messages.SetMissingKeyOrValueAccessor(() => "有欄位沒有填");
            messages.SetMissingRequestBodyRequiredValueAccessor(() => "沒有收到資料");
        }

        /// <summary>
        /// 登入 cookie、防偽 token、重設密碼連結都用這組金鑰加密，存起來重啟才不會讓大家被登出。
        /// 拿到金鑰就能偽造登入，所以放在專案資料夾以外，並用 Windows 帳號加密。
        /// 位置可用 DataProtection:KeyPath 指定，預設在執行帳號的 LocalAppData
        /// </summary>
        private static void AddKeyStorage(WebApplicationBuilder builder)
        {
            var path = builder.Configuration["DataProtection:KeyPath"];
            if (string.IsNullOrWhiteSpace(path))
                path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "tHerd", "AdminKeys");

            var protection = builder.Services.AddDataProtection()
                .SetApplicationName("tHerdBackend.Admin")
                .PersistKeysToFileSystem(new DirectoryInfo(path));
            if (OperatingSystem.IsWindows())
                protection.ProtectKeysWithDpapi();
        }
    }
}
