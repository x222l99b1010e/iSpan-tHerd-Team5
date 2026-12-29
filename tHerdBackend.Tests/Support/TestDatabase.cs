using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using System.Text.RegularExpressions;
using tHerdBackend.Composition;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Infra;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common;
using tHerdBackend.Services.Common.Auth;
using tHerdBackend.Services.USER;

namespace tHerdBackend.Tests.Support
{
	/// <summary>
	/// 測試專用的資料庫：每次執行都刪掉重建，跑完就刪除，不會碰到開發用的資料庫。
	/// 資料表依程式裡的資料庫模型建立；模型裡沒有的觸發程序放在 Database 資料夾
	/// </summary>
	public sealed class TestDatabase : IAsyncLifetime
	{
		private const string DatabaseName = "therd_test";
		private const string ServerVariable = "THERD_TEST_SQL";
		private const string DefaultServer = @"Server=(localdb)\MSSQLLocalDB;Integrated Security=true;TrustServerCertificate=true";

		private ServiceProvider _services = null!;

		public async Task InitializeAsync()
		{
			var connectionString = $"{Environment.GetEnvironmentVariable(ServerVariable) ?? DefaultServer};Database={DatabaseName}";
			_services = BuildServices(connectionString);

			await using var scope = NewScope();
			await scope.Db.Database.EnsureDeletedAsync();
			await scope.Db.Database.EnsureCreatedAsync();
			// EF 建立的資料庫會打開快照讀取，正式資料庫沒有。改成一樣，同時操作時互相等待的問題才測得出來
			await scope.Db.Database.ExecuteSqlRawAsync($"ALTER DATABASE {DatabaseName} SET READ_COMMITTED_SNAPSHOT OFF WITH ROLLBACK IMMEDIATE");
			// 登入憑證的資料表只在帳號的 DbContext 裡，用它自己的升級程式建立
			await scope.Get<ApplicationDbContext>().Database.MigrateAsync();
			await RunScriptsAsync(scope.Db);
			await SeedData.AddAsync(scope.Db);
		}

		public async Task DisposeAsync()
		{
			await using (var scope = NewScope()) await scope.Db.Database.EnsureDeletedAsync();
			await _services.DisposeAsync();
		}

		/// <summary>一個 scope 等於網站的一次請求，有自己的 DbContext。模擬兩個人同時操作時各開一個</summary>
		public TestScope NewScope() => new(_services.CreateAsyncScope());

		private static ServiceProvider BuildServices(string connectionString)
		{
			IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(EcpaySignature.Settings).Build();
			var services = new ServiceCollection();
			services.AddSingleton(configuration);
			services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = Environments.Development });
			services.AddLogging();
			services.AddFlexInfra(connectionString);
			services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString)
				// 帳號的其他欄位是用腳本改的，沒有寫進升級程式，EF 會當成有遺漏
				.ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning)));
			services.AddIdentityCore<ApplicationUser>()
				.AddRoles<ApplicationRole>()
				.AddEntityFrameworkStores<ApplicationDbContext>()
				.AddSignInManager()
				.AddDefaultTokenProviders()
				.AddErrorDescriber<ChineseIdentityErrorDescriber>();
			services.AddAuthentication().AddIdentityCookies();
			services.AddDataProtection().UseEphemeralDataProtectionProvider();
			services.AddtHerdBackend(configuration);
			services.AddUserAdmin();
			services.AddDistributedMemoryCache();
			services.AddMemberAccounts();
			services.AddSingleton<ISysAssetFileRepository, FakeUploads>();
			services.AddSingleton<SentMails>();
			services.AddSingleton<IEmailSender>(provider => provider.GetRequiredService<SentMails>());
			services.AddScoped<IRefreshTokenService, RefreshTokenService>();
			services.AddScoped<SignedInUser>();
			services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<SignedInUser>());
			return services.BuildServiceProvider();
		}

		private static async Task RunScriptsAsync(tHerdDBContext db)
		{
			var assembly = typeof(TestDatabase).Assembly;
			foreach (var name in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".sql", StringComparison.Ordinal)))
			{
				using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
				var script = await reader.ReadToEndAsync();
				foreach (var batch in Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline).Where(b => !string.IsNullOrWhiteSpace(b)))
					await db.Database.ExecuteSqlRawAsync(batch);
			}
		}
	}

	/// <summary>用到資料庫的測試放在同一組，共用一個資料庫、依序執行</summary>
	[CollectionDefinition(Name)]
	public class DatabaseCollection : ICollectionFixture<TestDatabase>
	{
		public const string Name = "Database";
	}

	public sealed class TestScope : IAsyncDisposable
	{
		private readonly AsyncServiceScope _scope;

		public TestScope(AsyncServiceScope scope) => _scope = scope;

		public tHerdDBContext Db => Get<tHerdDBContext>();

		public T Get<T>() where T : notnull => _scope.ServiceProvider.GetRequiredService<T>();

		public ValueTask DisposeAsync() => _scope.DisposeAsync();
	}

	/// <summary>目前登入的後台員工，由測試指定</summary>
	public class SignedInUser : ICurrentUser
	{
		public bool IsAuthenticated => true;
		public string Id { get; set; } = "";
		public int UserNumberId { get; set; }
		public string? Email => null;
		public string? FullName => null;
	}
}
