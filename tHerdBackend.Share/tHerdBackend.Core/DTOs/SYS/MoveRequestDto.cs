namespace tHerdBackend.Core.DTOs.SYS
{
    /// <summary>移動檔案與資料夾。檔案與資料夾的編號是兩套，分開傳，避免編號相同時一起被移動。</summary>
    public class MoveRequestDto
    {
        public List<int> FileIds { get; set; } = new();
        public List<int> FolderIds { get; set; } = new();
        public int? FolderId { get; set; }
    }
}
