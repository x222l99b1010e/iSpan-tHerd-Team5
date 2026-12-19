using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using tHerdBackend.CNT.Rcl.Helpers;
using tHerdBackend.Core.Interfaces.SYS;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	/// <summary>
	/// TinyMCE 編輯器的圖片／影片上傳（/CNT/upload/image、/CNT/upload/media）。
	/// 檔案存到雲端並登錄 SYS 圖片管理，原因見 <see cref="CntAssetUpload"/>。
	/// 上傳前檢查副檔名、類型、大小與檔案內容（同 <see cref="CntAssetUpload.CheckAsync"/>）。
	/// 回傳格式依 TinyMCE 規定：{ location: "圖片網址" }。
	/// </summary>
	[Area("CNT")]
	[Route("CNT/upload")]
	public class UploadController : Controller
	{
		private readonly ISysAssetFileService _files;
		private readonly ILogger<UploadController> _logger;

		public UploadController(ISysAssetFileService files, ILogger<UploadController> logger)
		{
			_files = files;
			_logger = logger;
		}

		[HttpPost("image")]
		[ValidateAntiForgeryToken]
		public Task<IActionResult> Image(IFormFile file)
			=> UploadAsync(file, CntAssetUpload.ImageExtensions, "圖片格式只接受 jpg、png、gif、webp");

		[HttpPost("media")]
		[ValidateAntiForgeryToken]
		public Task<IActionResult> Media(IFormFile file)
			=> UploadAsync(file, CntAssetUpload.VideoExtensions, "影片格式只接受 mp4、webm、ogg");

		private async Task<IActionResult> UploadAsync(IFormFile file, string[] allowed, string typeError)
		{
			var error = await CntAssetUpload.CheckAsync(file, allowed, typeError, HttpContext.RequestAborted);
			if (error != null)
				return BadRequest(new { message = error });

			string? url;
			try
			{
				url = await CntAssetUpload.UploadAsync(_files, file, "PageBlocks", HttpContext.RequestAborted);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				_logger.LogError(ex, "CNT 編輯器上傳失敗");
				url = null;
			}

			if (url == null)
				return StatusCode(StatusCodes.Status502BadGateway, new { message = "上傳到雲端失敗，請稍後再試" });

			return Ok(new { location = url });
		}
	}
}
