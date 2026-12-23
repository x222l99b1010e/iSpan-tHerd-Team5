using Dapper;
using Microsoft.Extensions.Caching.Memory;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Infra.DBSetting;

namespace tHerdBackend.Infra.Repository.SYS
{
    public class SysProgramConfigRepository : ISysProgramConfigRepository
    {
        private const string CacheKey = "sidebar-menu";
        private const string DefaultIcon = "fas fa-fw fa-folder";
        // 每一頁的側欄和標題都要用；選單只會從資料庫改，改完最多一分鐘後生效
        private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(1);

        private readonly ISqlConnectionFactory _factory;
        private readonly IMemoryCache _cache;

        public SysProgramConfigRepository(ISqlConnectionFactory factory, IMemoryCache cache)
        {
            _factory = factory;
            _cache = cache;
        }

        public async Task<IReadOnlyList<MenuModuleDto>> GetSidebarAsync()
        {
            if (_cache.TryGetValue(CacheKey, out IReadOnlyList<MenuModuleDto>? hit) && hit != null) return hit;

            using var db = _factory.Create();
            var rows = await db.QueryAsync<MenuRow>(@"
SELECT pc.ModuleId, pc.ProgId, pc.ProgName, pc.Icon, pc.Area, pc.Controller, pc.ActionName, pc.OrderSeq, sc.CodeDesc AS ModuleName
FROM SYS_ProgramConfig pc
LEFT JOIN SYS_Code sc ON sc.ModuleId = 'SYS' AND sc.CodeId = '01' AND sc.CodeNo = pc.ModuleId
WHERE pc.IsActive = 1
ORDER BY sc.GroupName, pc.ModuleId, pc.OrderSeq, pc.ProgId;");

            var modules = rows.GroupBy(r => r.ModuleId, StringComparer.OrdinalIgnoreCase)
                .Select(g => new MenuModuleDto
                {
                    ModuleId = g.Key,
                    ModuleName = g.First().ModuleName ?? g.Key,
                    // 模組的圖示用第一個有設定圖示的頁面
                    Icon = g.Select(r => r.Icon).FirstOrDefault(icon => !string.IsNullOrWhiteSpace(icon)) ?? DefaultIcon,
                    Items = g.Select(r => new MenuItemDto
                    {
                        ProgId = r.ProgId,
                        ProgName = r.ProgName,
                        Area = r.Area,
                        Controller = r.Controller,
                        ActionName = r.ActionName,
                        OrderSeq = r.OrderSeq,
                        Icon = r.Icon ?? string.Empty
                    }).ToList()
                })
                .ToList();

            _cache.Set(CacheKey, (IReadOnlyList<MenuModuleDto>)modules, CacheTtl);
            return modules;
        }

        private sealed class MenuRow
        {
            public string ModuleId { get; set; } = string.Empty;
            public string? ModuleName { get; set; }
            public string ProgId { get; set; } = string.Empty;
            public string ProgName { get; set; } = string.Empty;
            public string? Area { get; set; }
            public string? Controller { get; set; }
            public string? ActionName { get; set; }
            public int OrderSeq { get; set; }
            public string? Icon { get; set; }
        }
    }
}
