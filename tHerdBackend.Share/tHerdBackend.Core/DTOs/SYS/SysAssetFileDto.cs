using Microsoft.AspNetCore.Http;

namespace tHerdBackend.Core.DTOs;

/// <summary>圖庫裡的一個檔案</summary>
public class SysAssetFileDto
{
	public int FileId { get; set; }
	public string FileUrl { get; set; } = string.Empty;
	public string? MimeType { get; set; }
	public string? AltText { get; set; }
}

/// <summary>一次上傳：ModuleId、ProgId 決定放在哪個資料夾（例如 PROD／Products）</summary>
public class AssetFileUploadDto
{
	public string ModuleId { get; set; } = string.Empty;
	public string ProgId { get; set; } = string.Empty;

	/// <summary>true 放雲端；false 放在這台主機的 wwwroot/uploads</summary>
	public bool IsExternal { get; set; } = true;

	public List<AssetFileDetailsDto> Meta { get; set; } = new();
}

public class AssetFileDetailsDto
{
	public IFormFile File { get; set; } = default!;
	public string? AltText { get; set; }
	public string? Caption { get; set; }
	public bool IsActive { get; set; } = true;
}

public sealed record UploadedAsset(int FileId, string FileUrl);

/// <summary>上傳結果：存好的檔案，以及沒有成功的檔名（原因記在 log）</summary>
public sealed record AssetUploadResult(List<UploadedAsset> Files, List<string> Failed);
