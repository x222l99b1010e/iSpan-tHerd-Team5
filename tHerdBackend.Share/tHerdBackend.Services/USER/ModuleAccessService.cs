using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;
using System.Security.Claims;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	/// <summary>
	/// 角色可以使用哪些模組（USER_RoleModule）。後台每個請求都要查，所以依角色組合快取 30 秒，
	/// 在「角色與權限」存檔後呼叫 <see cref="Invalidate"/> 立刻清掉。
	/// </summary>
	public class ModuleAccessService
	{
		private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);
		private static CancellationTokenSource _reset = new();

		private readonly IMemoryCache _cache;
		private readonly tHerdDBContext _db;
		private readonly ApplicationDbContext _app;
		private readonly ISysProgramConfigRepository _menu;

		public ModuleAccessService(IMemoryCache cache, tHerdDBContext db, ApplicationDbContext app, ISysProgramConfigRepository menu)
		{
			_cache = cache;
			_db = db;
			_app = app;
			_menu = menu;
		}

		/// <summary>角色設定改過之後，讓所有快取失效</summary>
		public static void Invalidate()
		{
			var old = Interlocked.Exchange(ref _reset, new CancellationTokenSource());
			old.Cancel();
			old.Dispose();
		}

		/// <summary>這個人的所有角色合起來可以使用的模組代碼；null 是不受限（超級管理員）</summary>
		public async Task<IReadOnlySet<string>?> GetModulesAsync(ClaimsPrincipal user)
		{
			var names = user.FindAll(ClaimTypes.Role).Select(c => c.Value).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
			if (names.Contains(RoleNames.SuperAdmin)) return null;
			if (names.Count == 0) return new HashSet<string>();

			var key = "module-access:" + string.Join("|", names);
			if (_cache.TryGetValue(key, out HashSet<string>? hit) && hit != null) return hit;

			var roleIds = await _app.Roles.AsNoTracking()
				.Where(r => names.Contains(r.Name!))
				.Select(r => r.Id)
				.ToListAsync();

			var modules = roleIds.Count == 0
				? new List<string>()
				: await _db.UserRoleModules.AsNoTracking()
					.Where(x => roleIds.Contains(x.AdminRoleId))
					.Select(x => x.ModuleId)
					.Distinct()
					.ToListAsync();

			var set = new HashSet<string>(modules, StringComparer.OrdinalIgnoreCase);
			_cache.Set(key, set, new MemoryCacheEntryOptions()
				.SetAbsoluteExpiration(CacheTtl)
				.AddExpirationToken(new CancellationChangeToken(_reset.Token)));
			return set;
		}

		/// <summary>有權限的第一個模組裡，第一個選單頁面的網址；沒有就回 null</summary>
		public async Task<string?> GetLandingUrlAsync(IReadOnlySet<string> modules)
		{
			var menu = await _menu.GetSidebarAsync();
			foreach (var module in menu)
			{
				if (!modules.Contains(module.ModuleId)) continue;
				var item = module.Items
					.Where(i => !string.IsNullOrWhiteSpace(i.Area) && !string.IsNullOrWhiteSpace(i.Controller))
					.OrderBy(i => i.OrderSeq)
					.FirstOrDefault();
				if (item != null)
					return $"/{item.Area}/{item.Controller}/{(string.IsNullOrWhiteSpace(item.ActionName) ? "Index" : item.ActionName)}";
			}
			return null;
		}
	}
}
