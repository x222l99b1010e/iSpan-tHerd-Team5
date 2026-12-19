using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;                 // 引用 JsonSerializer
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs;          // 引用 AssetFileUploadDto 和 AssetFileDetailsDto
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.DTOs.SYS;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Infra.Models; // 引用 ISysAssetFileService

/// <summary>
/// 接收 TinyMCE 的請求，將其轉換為您後端服務所需的格式，然後使用 JSON 解析技巧來處理回傳結果。
/// 使用 JSON 序列化/反序列化 的技巧。將 SysAssetFileRepository 回傳的未知 object 轉換為一個 JSON 字串，然後再將這個字串解析為一個我們可以安全操作的結構 (JsonDocument)
/// </summary>
[Area("SUP")]
[Route("api/assets")] // API 基礎路由
[ApiController]
public class AssetsController : ControllerBase
{
	private readonly ISysAssetFileService _assetFileService;
	private readonly tHerdDBContext _context;
	private readonly ILogger<AssetsController> _logger;

	// 用網址上傳：大小上限、允許的圖片格式
	private const long MaxRemoteImageBytes = 5 * 1024 * 1024;
	private static readonly HashSet<string> AllowedImageTypes = new(StringComparer.OrdinalIgnoreCase)
	{
		"image/jpeg", "image/png", "image/gif", "image/webp"
	};

	// 下載外部圖片專用的 HttpClient：10 秒逾時、不自動轉址，
	// 連線前檢查解析出的 IP，擋掉本機、內網、保留位址（避免 SSRF 與 DNS rebinding）
	private static readonly HttpClient RemoteImageClient = new(new SocketsHttpHandler
	{
		AllowAutoRedirect = false,
		ConnectTimeout = TimeSpan.FromSeconds(5),
		ConnectCallback = async (ctx, ct) =>
		{
			var addresses = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct);
			var target = addresses.FirstOrDefault(IsPublicAddress)
				?? throw new HttpRequestException("目標位址不允許");
			if (addresses.Any(a => !IsPublicAddress(a)))
				throw new HttpRequestException("目標位址不允許");
			var socket = new Socket(target.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
			try
			{
				await socket.ConnectAsync(new IPEndPoint(target, ctx.DnsEndPoint.Port), ct);
				return new NetworkStream(socket, ownsSocket: true);
			}
			catch
			{
				socket.Dispose();
				throw;
			}
		}
	})
	{
		Timeout = TimeSpan.FromSeconds(10)
	};

	public AssetsController(ISysAssetFileService assetFileService, tHerdDBContext context, ILogger<AssetsController> logger)
	{
		_assetFileService = assetFileService;
		_context = context;
		_logger = logger;
	}

	// 只允許公開網路位址
	private static bool IsPublicAddress(IPAddress ip)
	{
		if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
		if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any) || ip.Equals(IPAddress.None))
			return false;
		if (ip.AddressFamily == AddressFamily.InterNetwork)
		{
			var b = ip.GetAddressBytes();
			return !(b[0] == 10
				|| b[0] == 0
				|| (b[0] == 100 && b[1] >= 64 && b[1] <= 127)   // 100.64/10
				|| b[0] == 127
				|| (b[0] == 169 && b[1] == 254)                 // link-local / 雲端 metadata
				|| (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
				|| (b[0] == 192 && b[1] == 168)
				|| (b[0] == 192 && b[1] == 0 && b[2] == 0)
				|| (b[0] == 198 && (b[1] == 18 || b[1] == 19))
				|| b[0] >= 224);                                 // multicast / 保留
		}
		if (ip.AddressFamily == AddressFamily.InterNetworkV6)
		{
			if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast) return false;
			var b = ip.GetAddressBytes();
			if ((b[0] & 0xFE) == 0xFC) return false;              // fc00::/7
			return true;
		}
		return false;
	}

	#region === 檔案上傳 (Upload) ===

	/// <summary>
	/// 接收 TinyMCE 上傳的圖片，存入資料庫並回傳 URL。
	/// </summary>
	/// <param name="file">TinyMCE 自動發送的圖片檔案，參數名必須是 "file"。</param>
	[HttpPost("upload-content-image")]
	public async Task<IActionResult> UploadForTinyMce([FromForm] TinyMceUploadDto dto)
	{
		if (!ModelState.IsValid)
		{
			return BadRequest(ModelState);
		}

		try
		{
			// ✅ 讓 Meta 仍是 List，但只有一筆
			var meta = new AssetFileDetailsDto
			{
				File = dto.File,
				AltText = dto.AltText,
				Caption = dto.Caption,
				//IsActive = dto.IsActiveBool
				IsActive = true

			};

			var uploadDto = new AssetFileUploadDto
			{
				ModuleId = "SUP",
				ProgId = dto.BlockType,
				Meta = new List<AssetFileDetailsDto> { meta }
			};

			// ✅ 呼叫 AddFilesAsync，內部仍會拿到 List，但只含單一元素
			object resultObject = await _assetFileService.AddFilesAsync(uploadDto);

			return ParseUploadResult(resultObject);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "上傳內容圖片失敗");
			return StatusCode(500, new { error = new { message = "上傳圖片失敗，請稍後再試" } });
		}
	}


	/// <summary>
	/// 從指定的 URL 下載圖片，上傳到 Cloudinary 並存入資料庫。
	/// </summary>
	[HttpPost("upload-by-url")]
	public async Task<IActionResult> UploadByUrl([FromBody] UploadByUrlDto dto)
	{
		if (!ModelState.IsValid
			|| dto.ImageUrl == null || dto.ImageUrl.Length > 2048
			|| !Uri.TryCreate(dto.ImageUrl, UriKind.Absolute, out var imageUri)
			|| (imageUri.Scheme != Uri.UriSchemeHttps && imageUri.Scheme != Uri.UriSchemeHttp))
		{
			return BadRequest(new { error = new { message = "請提供有效的 http 或 https 圖片網址。" } });
		}

		try
		{
			// 1. 從 URL 下載圖片（只連公開位址、10 秒逾時、不轉址、最多 5 MB、必須是圖片）
			using var response = await RemoteImageClient.GetAsync(imageUri, HttpCompletionOption.ResponseHeadersRead, HttpContext.RequestAborted);
			if (!response.IsSuccessStatusCode)
				return BadRequest(new { error = new { message = "無法從指定的 URL 下載圖片。" } });

			var contentType = response.Content.Headers.ContentType?.MediaType ?? "";
			if (!AllowedImageTypes.Contains(contentType))
				return BadRequest(new { error = new { message = "網址內容不是支援的圖片格式（jpg、png、gif、webp）。" } });
			if (response.Content.Headers.ContentLength > MaxRemoteImageBytes)
				return BadRequest(new { error = new { message = "圖片不可超過 5 MB。" } });

			var imageStream = new MemoryStream();
			await using (var remote = await response.Content.ReadAsStreamAsync(HttpContext.RequestAborted))
			{
				var buffer = new byte[81920];
				int read;
				while ((read = await remote.ReadAsync(buffer, HttpContext.RequestAborted)) > 0)
				{
					if (imageStream.Length + read > MaxRemoteImageBytes)
						return BadRequest(new { error = new { message = "圖片不可超過 5 MB。" } });
					imageStream.Write(buffer, 0, read);
				}
			}
			imageStream.Position = 0;
			var fileName = Path.GetFileName(imageUri.AbsolutePath);
			if (string.IsNullOrWhiteSpace(fileName)) fileName = "image";

			// 2. 模擬 IFormFile
			var formFile = new FormFile(imageStream, 0, imageStream.Length, "file", fileName)
			{
				Headers = new HeaderDictionary(),
				ContentType = contentType
			};

			// 3. 獲取 FolderId
			//int? folderId = await GetFolderIdByBlockType(dto.BlockType);
			// 【簡化】同樣不再需要查詢 FolderId

			// 4. 準備上傳 DTO
			// ✅ 將單一檔案封裝為 List
			var uploadDto = new AssetFileUploadDto
			{
				ModuleId = "SUP",
				ProgId = dto.BlockType,
				Meta = new List<AssetFileDetailsDto>
				{
					new AssetFileDetailsDto
					{
						File = formFile,
						AltText = dto.AltText,
						Caption = dto.Caption,
						//IsActive = dto.IsActiveBool
						IsActive = true

					}
				}
			};

			// 5. 呼叫現有的上傳服務
			object resultObject = await _assetFileService.AddFilesAsync(uploadDto);

			// 6. 解析結果並回傳
			return ParseUploadResult(resultObject);
		}
		catch (HttpRequestException ex)
		{
			_logger.LogWarning(ex, "用網址上傳圖片：下載失敗 {Host}", imageUri.Host);
			return BadRequest(new { error = new { message = "無法從指定的 URL 下載圖片。" } });
		}
		catch (TaskCanceledException)
		{
			return BadRequest(new { error = new { message = "下載圖片逾時。" } });
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "用網址上傳圖片失敗");
			return StatusCode(500, new { error = new { message = "上傳圖片失敗，請稍後再試" } });
		}
	}

	#endregion

	#region === 資料夾與檔案管理 (Folder & File Management) ===

	/// <summary>
	/// 取得指定資料夾下的內容 (子資料夾與檔案)
	/// </summary>
	[HttpGet("folder-items")]
	public async Task<IActionResult> GetFolderItems(
		[FromQuery] int? parentId,
		[FromQuery] string? keyword,
		[FromQuery] int? start,
		[FromQuery] int? length,
		[FromQuery] int draw = 1,
		[FromQuery] string? orderColumn = "Name",
		[FromQuery] string? orderDir = "asc",
		[FromQuery] string? blockType = null)  // 新增區塊類型參數)
	{
		// 固定使用 AltText 排序
		orderColumn = "AltText";
		orderDir = "asc";

		var result = await _assetFileService.GetPagedFolderItems(parentId, keyword, start, length, draw, orderColumn, orderDir);

		// 根據區塊類型設定每行卡片數與顯示資訊
		int cardsPerRow = 6; // 預設每行 6 張卡片
		string cardInfoField = "Caption"; // 預設顯示 Caption

		if (!string.IsNullOrWhiteSpace(blockType))
		{
			if (blockType.Equals("Banner", StringComparison.OrdinalIgnoreCase))
			{
				cardsPerRow = 3; // Banner 區塊每行 3 張卡片
			}
		}

		// 封裝回傳，附加卡片設定
		var response = new
		{
			data = result,
			cardsPerRow = cardsPerRow,
			cardInfoField = cardInfoField
		};

		return Ok(response);
	}

	/// <summary>
	/// 建立新資料夾
	/// </summary>
	[HttpPost("create-folder")]
	public async Task<IActionResult> CreateFolder([FromBody] CreateFolderDto dto)
	{
		if (string.IsNullOrWhiteSpace(dto.FolderName))
		{
			return BadRequest(new { success = false, message = "資料夾名稱不可為空。" });
		}
		var result = await _assetFileService.CreateFolderAsync(dto.FolderName, dto.ParentId);
		return Ok(result);
	}

	/// <summary>
	/// 重新命名資料夾
	/// </summary>
	[HttpPost("rename-folder")]
	public async Task<IActionResult> RenameFolder([FromBody] SysFolderDto dto)
	{
		if (dto.FolderId == 0 || string.IsNullOrWhiteSpace(dto.FolderName))
		{
			return BadRequest(new { success = false, message = "缺少必要的資料夾資訊。" });
		}
		var result = await _assetFileService.RenameFolder(dto);
		return Ok(result);
	}

	/// <summary>
	/// 刪除空資料夾
	/// </summary>
	[HttpDelete("delete-folder/{folderId}")]
	public async Task<IActionResult> DeleteFolder(int folderId)
	{
		var result = await _assetFileService.DeleteFolder(folderId);
		return Ok(result);
	}

	/// <summary>
	/// 移動檔案或資料夾
	/// </summary>
	[HttpPost("move-items")]
	public async Task<IActionResult> MoveItems([FromBody] MoveRequestDto dto)
	{
		// 檔案與資料夾的編號是兩套，分開送（FileIds、FolderIds）
		if (dto == null || ((dto.FileIds?.Count ?? 0) + (dto.FolderIds?.Count ?? 0)) == 0)
		{
			return BadRequest(new { success = false, message = "請提供要移動的項目 ID。" });
		}
		var result = await _assetFileService.MoveToFolder(dto);
		return Ok(result);
	}

	/// <summary>
	/// 批次刪除檔案 (軟刪除)
	/// </summary>
	[HttpPost("batch-delete-files")]
	public async Task<IActionResult> BatchDeleteFiles([FromBody] List<int> ids)
	{
		if (ids == null || !ids.Any())
		{
			return BadRequest(new { success = false, message = "請提供要刪除的檔案 ID。" });
		}
		// 【修正】方法名稱 BatchDeleteFilesAsync -> BatchDelete
		var result = await _assetFileService.BatchDelete(ids);
		return Ok(result);
	}

	/// <summary>
	/// 取得指定資料夾的麵包屑路徑
	/// </summary>
	[HttpGet("breadcrumb/{folderId}")]
	public async Task<IActionResult> GetBreadcrumb(int folderId)
	{
		var result = await _assetFileService.GetBreadcrumbPath(folderId);
		return Ok(result);
	}

	#endregion

	#region === 私有輔助方法 (Private Helper Methods) ===

	/// <summary>
	/// 根據前端傳來的區塊類型字串（"Banner", "Accordion", "Article"），去 SYS_Folders 資料表中查詢對應的 FolderId
	/// </summary>
	private async Task<int?> GetFolderIdByBlockType(string blockType)
	{
		if (string.IsNullOrWhiteSpace(blockType)) return null;

		// 根據 blockType 查詢 FolderId
		return await _context.SysFolders
			.Where(f => f.FolderName.Equals(blockType, StringComparison.OrdinalIgnoreCase))
			.Select(f => (int?)f.FolderId)
			.FirstOrDefaultAsync();
	}

	/// <summary>
	/// 【核心變更】解析 AddFilesAsync 服務的回傳結果。
	/// 現在它解析的是 Repository 回傳的標準格式 { success, message, data: { files: [...] } }
	/// </summary>
	private IActionResult ParseUploadResult(object resultObject)
	{
		var jsonString = JsonSerializer.Serialize(resultObject);
		using var doc = JsonDocument.Parse(jsonString);
		var root = doc.RootElement;

		if (root.TryGetProperty("success", out var successElement) && successElement.GetBoolean())
		{
			if (!root.TryGetProperty("data", out var dataElement))
				return BadRequest(new { error = new { message = "上傳成功，但找不到 data 區塊。" } });

			JsonElement filesElement;

			// 🧩 第一種情況：data = { files: [...] }
			if (dataElement.ValueKind == JsonValueKind.Object &&
				dataElement.TryGetProperty("files", out filesElement))
			{
				if (filesElement.ValueKind == JsonValueKind.Array && filesElement.GetArrayLength() > 0)
				{
					var firstFile = filesElement[0];
					return ExtractFileResult(firstFile);
				}
			}
			// 🧩 第二種情況：data = [ {...}, {...} ]
			else if (dataElement.ValueKind == JsonValueKind.Array && dataElement.GetArrayLength() > 0)
			{
				var firstFile = dataElement[0];
				return ExtractFileResult(firstFile);
			}
			// 🧩 第三種情況：data = {...} (單一物件)
			else if (dataElement.ValueKind == JsonValueKind.Object)
			{
				return ExtractFileResult(dataElement);
			}

			return BadRequest(new { error = new { message = "上傳成功，但解析回傳資料時發生錯誤。" } });
		}
		else
		{
			string errorMessage = "上傳失敗";
			if (root.TryGetProperty("message", out var messageElement))
				errorMessage = messageElement.GetString() ?? errorMessage;

			return BadRequest(new { error = new { message = errorMessage } });
		}
	}

	// ✅ 專用：提取 FileUrl / FileId
	private IActionResult ExtractFileResult(JsonElement element)
	{
		if (element.TryGetProperty("FileUrl", out var fileUrlElement))
		{
			int fileId = element.TryGetProperty("FileId", out var fileIdElement)
				? fileIdElement.GetInt32()
				: 0;

			return Ok(new
			{
				location = fileUrlElement.GetString(),
				fileId = fileId
			});
		}

		return BadRequest(new { error = new { message = "找不到 FileUrl 屬性。" } });
	}

	#endregion

}