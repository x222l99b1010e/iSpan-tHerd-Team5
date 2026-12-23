using tHerdBackend.Core.DTOs.SYS;

namespace tHerdBackend.Core.Interfaces.SYS
{
    public interface ISysProgramConfigRepository
    {
        /// <summary>啟用中的選單。結果會快取，呼叫端不要直接改內容</summary>
        Task<IReadOnlyList<MenuModuleDto>> GetSidebarAsync();
    }
}
