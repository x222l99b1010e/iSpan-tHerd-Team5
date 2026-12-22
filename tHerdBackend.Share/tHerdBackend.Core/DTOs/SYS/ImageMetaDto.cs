namespace tHerdBackend.Core.DTOs.SYS
{
    /// <summary>「圖片資訊」視窗可以修改的欄位</summary>
    public class ImageMetaDto
    {
        public int FileId { get; set; }
        public string? AltText { get; set; }
        public string? Caption { get; set; }
        public bool IsActive { get; set; }
    }
}
