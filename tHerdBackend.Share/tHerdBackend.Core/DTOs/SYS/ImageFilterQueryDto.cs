namespace tHerdBackend.Core.DTOs.SYS
{
    /// <summary>
    /// 依「模組／程式」資料夾查詢圖片（選擇圖片視窗用）
    /// </summary>
    public class ImageFilterQueryDto
    {
        public const int MaxPageSize = 100;

        public string ModuleId { get; set; } = "";
        public string ProgId { get; set; } = "";
        public string? Keyword { get; set; }

        /// <summary>只列啟用的（選擇圖片時停用的不能再選）</summary>
        public bool ActiveOnly { get; set; }

        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 30;
    }
}
