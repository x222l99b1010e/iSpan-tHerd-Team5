using CloudinaryDotNet;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using tHerdBackend.Composition;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.PROD;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;
using tHerdBackend.Infra.Repository.PROD;
using tHerdBackend.Infra.Repository.SYS;
using tHerdBackend.Services.CNT;
using tHerdBackend.Services.Common;
using tHerdBackend.Services.Common.Auth;
using tHerdBackend.Services.CS;
using tHerdBackend.Services.ORD;
using tHerdBackend.Services.SUP;
using tHerdBackend.Services.USER;
using tHerdBackend.SharedApi.Hubs;
using tHerdBackend.SharedApi.Infrastructure;
using tHerdBackend.SharedApi.Infrastructure.Auth;

namespace tHerdBackend.SharedApi
{
	public class Program
	{
		public static void Main(string[] args)
		{
			var builder = WebApplication.CreateBuilder(args);
			builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

			var missingSettings = RequiredSettings.Check(builder.Configuration, builder.Environment);
			var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")!;

			// === 帳號（Identity），和後台同一個資料庫 ===
			builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString));
			builder.Services
				.AddIdentity<ApplicationUser, ApplicationRole>(options =>
				{
					options.SignIn.RequireConfirmedEmail = true;

					options.Password.RequiredLength = 8;
					options.Password.RequireDigit = true;
					options.Password.RequireLowercase = true;
					options.Password.RequireUppercase = true;
					options.Password.RequireNonAlphanumeric = true;

					options.Lockout.MaxFailedAccessAttempts = 5;
					options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
					options.Lockout.AllowedForNewUsers = true;

					options.User.RequireUniqueEmail = true;
				})
				.AddEntityFrameworkStores<ApplicationDbContext>()
				.AddDefaultTokenProviders()
				.AddErrorDescriber<ChineseIdentityErrorDescriber>();

			builder.Services.AddKeyStorage(builder.Configuration, "tHerdBackend.SharedApi", "ApiKeys");

			// === 寄信 ===
			builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("SmtpSettings"));
			builder.Services.AddTransient<IEmailSender, SmtpEmailSender>();

			// === 登入 ===
			AddAuthentication(builder);
			builder.Services.AddAuthorization();
			builder.Services.AddHttpContextAccessor();
			builder.Services.AddHttpClient();
			builder.Services.AddMemoryCache();
			builder.Services.AddDistributedMemoryCache();
			builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
			builder.Services.AddScoped<IRefreshTokenService, RefreshTokenService>();
			builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
			builder.Services.AddScoped<ICurrentUser, CurrentUser>();
			builder.Services.AddScoped<AccountStatusCheck>();
			builder.Services.AddScoped<RecaptchaVerifier>();
			builder.Services.AddScoped<SignInSession>();
			builder.Services.AddMemberAccounts();
			builder.Services.AddRateLimits(builder.Configuration);

			// === 業務資料 ===
			builder.Services.AddScoped<ISqlConnectionFactory>(sp => new SqlConnectionFactory(connectionString));
			builder.Services.AddDbContext<tHerdDBContext>(options => options.UseSqlServer(connectionString));
			builder.Services.AddtHerdBackend(builder.Configuration);
			// 綠界與 LINE Pay 的設定只有這個網站有
			builder.Services.AddHostedService<ArticlePaymentWorker>();
			builder.Services.AddHostedService<UnpaidOrderWorker>();
			builder.Services.AddScoped<ISysAssetFileRepository, SysAssetFileRepository>();
			builder.Services.AddScoped<IShoppingCartRepository, ShoppingCartRepository>();

			// === 即時客服 ===
			builder.Services.AddSignalR();
			builder.Services.AddSingleton<ChatPresence>();
			builder.Services.AddHostedService<ChatRetentionWorker>();
			builder.Services.AddHostedService<ChatAccountWorker>();

			// === 綠界物流（金流設定在 AddORDModule） ===
			builder.Services.Configure<ECPayLogisticsConfig>(builder.Configuration.GetSection("ECPay:Logistics"));

			// === Cloudinary ===
			var cloudinarySection = builder.Configuration.GetSection("CloudinarySettings");
			builder.Services.Configure<CloudinarySettings>(cloudinarySection);
			var cloudinary = cloudinarySection.Get<CloudinarySettings>()!;
			builder.Services.AddSingleton(new Cloudinary(new Account(cloudinary.CloudName, cloudinary.ApiKey, cloudinary.ApiSecret)));

			// === 允許跨來源呼叫的網站：部署時在 Cors:AllowedOrigins 填陣列，沒設定就用本機開發的網址 ===
			var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
			if (allowedOrigins is not { Length: > 0 })
				allowedOrigins = ["http://localhost:5173", "https://localhost:5173", "https://localhost:7157"];
			builder.Services.AddCors(options => options.AddPolicy("AllowFrontend", policy =>
				policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

			builder.Services.AddControllers(options =>
			{
				options.Filters.Add<UserFacingExceptionFilter>();
			}).ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = InvalidRequest.Respond);
			AddSwagger(builder.Services);

			var app = builder.Build();
			if (missingSettings.Length > 0) app.Logger.LogWarning("這些設定還沒填，對應的功能不能用：{Settings}", string.Join("、", missingSettings));

			app.UseForwardedHeaders();
			if (app.Environment.IsDevelopment())
			{
				app.UseSwagger();
				app.UseSwaggerUI();
			}
			else
			{
				app.UseHsts();
			}
			app.UseSecurityHeaders();
			app.UseMiddleware<UnexpectedErrorMiddleware>();
			app.UseHttpsRedirection();
			app.UseRouting();
			app.UseCors("AllowFrontend");
			app.UseRateLimiter();
			app.UseAuthentication();
			app.UseMiddleware<ExpiredSignInMiddleware>();
			app.UseAuthorization();

			app.MapControllers();
			app.MapHub<ChatHub>("/chatHub", options => options.CloseOnAuthenticationExpiration = true);
			app.Run();
		}

		private static void AddAuthentication(WebApplicationBuilder builder)
		{
			JwtSecurityTokenHandler.DefaultInboundClaimTypeMap.Clear();
			JwtSecurityTokenHandler.DefaultOutboundClaimTypeMap.Clear();

			// Google 登入走到一半時的暫存，只留十分鐘
			builder.Services.ConfigureExternalCookie(options =>
			{
				options.Cookie.Name = ".ExternalAuth.Temp";
				options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
				options.SlidingExpiration = false;
				options.Cookie.SameSite = SameSiteMode.None;
				options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
			});

			var jwt = builder.Configuration.GetSection("Jwt");
			var signingKey = jwt["SigningKey"]!;
			builder.Services
				.AddAuthentication(options =>
				{
					options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
					options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
					options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
				})
				.AddJwtBearer(options =>
				{
					options.MapInboundClaims = false;
					options.TokenValidationParameters = new TokenValidationParameters
					{
						ValidateIssuerSigningKey = true,
						IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
						ValidateIssuer = true,
						ValidIssuer = jwt["Issuer"],
						ValidateAudience = true,
						ValidAudience = jwt["Audience"],
						ValidateLifetime = true,
						ClockSkew = TimeSpan.Zero,
						RoleClaimType = "role",
						NameClaimType = "sub"
					};
					options.Events = new JwtBearerEvents
					{
						// 聊天室用 WebSocket 連線，瀏覽器沒辦法帶標頭，憑證放在網址參數
						OnMessageReceived = context =>
						{
							var token = context.Request.Query["access_token"];
							if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/chatHub")) context.Token = token;
							return Task.CompletedTask;
						},
						OnTokenValidated = async context =>
						{
							var principal = context.Principal!;
							var userId = principal.FindFirstValue("sub");
							var check = context.HttpContext.RequestServices.GetRequiredService<AccountStatusCheck>();
							if (!await check.IsValidAsync(userId, principal.FindFirstValue(JwtTokenService.StampClaim)))
							{
								context.Fail("帳號已停用，或登入已經失效");
								return;
							}
							// Identity 用 NameIdentifier 找目前的使用者
							((ClaimsIdentity)principal.Identity!).AddClaim(new Claim(ClaimTypes.NameIdentifier, userId!));
						},
						OnChallenge = async context =>
						{
							context.HandleResponse();
							context.Response.StatusCode = StatusCodes.Status401Unauthorized;
							await context.Response.WriteAsJsonAsync(ApiResponse<object>.Fail("請先登入"));
						}
					};
				})
				.AddGoogle(options =>
				{
					options.ClientId = builder.Configuration["Authentication:Google:ClientId"]!;
					options.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"]!;
					options.CallbackPath = "/signin-google";
					options.SignInScheme = IdentityConstants.ExternalScheme;
					// Google 是否確認過這個信箱（userinfo v2 是 verified_email、OpenID 是 email_verified）
					options.ClaimActions.MapJsonKey("email_verified", "verified_email");
					options.ClaimActions.MapJsonKey("email_verified", "email_verified");
					options.Events.OnRemoteFailure = ReturnFromFailedGoogleAsync;
				});
		}

		// 在 Google 按取消，或 Google 回報錯誤：照原本的路徑回去，前台會說明沒有登入成功
		private static Task ReturnFromFailedGoogleAsync(RemoteFailureContext context)
		{
			if (context.Request.Query["error"] != "access_denied")
				context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>().LogWarning(context.Failure, "Google 登入失敗");
			context.Response.Redirect(context.Properties?.RedirectUri ?? "/api/auth/ExternalLoginCallback");
			context.HandleResponse();
			return Task.CompletedTask;
		}

		private static void AddSwagger(IServiceCollection services)
		{
			services.AddEndpointsApiExplorer();
			services.AddSwaggerGen(options =>
			{
				options.SwaggerDoc("v1", new OpenApiInfo { Title = "tHerd API", Version = "v1" });
				options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
				{
					Description = "輸入 JWT Token，格式: Bearer {token}",
					Name = "Authorization",
					In = ParameterLocation.Header,
					Type = SecuritySchemeType.ApiKey,
					Scheme = "Bearer"
				});
				options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
				{
					[new OpenApiSecuritySchemeReference("Bearer", document)] = []
				});
			});
		}
	}
}
