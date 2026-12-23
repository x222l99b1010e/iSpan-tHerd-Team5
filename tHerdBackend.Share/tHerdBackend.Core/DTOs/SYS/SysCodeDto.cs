namespace tHerdBackend.Core.DTOs.SYS
{
    /// <summary>
    /// 菜單主檔
    /// </summary>
    public class SysCodeDto
    {
        public string CodeId { get; set; } = string.Empty;
        public string CodeNo { get; set; } = string.Empty;
        public string CodeDesc { get; set; } = string.Empty;
        public string Memo { get; set; } = string.Empty;
        public string GroupName { get; set; } = string.Empty;
        public string ProgId { get; set; } = string.Empty;
    }
}
