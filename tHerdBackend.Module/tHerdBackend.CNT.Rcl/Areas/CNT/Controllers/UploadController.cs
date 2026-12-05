using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.CNT.Rcl.Helpers;
using tHerdBackend.Core.Interfaces.SYS;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.Controllers
{
	/// <summary>
	/// TinyMCE 編輯器的圖片／影片上傳（/CNT/upload/image、/CNT/upload/media）。
	/// 檔案存到雲端並登錄 SYS 圖片管理，原因見 <see cref="CntAssetUpload"/>。
	/// 回傳格式依 TinyMCE 規定：{ location: "圖片網址" }。
	/// </summary>
	[Area("CNT")]
	[Route("CNT/upload")]
	public class UploadController : Controller
	{
		private readonly ISysAssetFileService _files;

		public UploadController(ISysAssetFileService files)
		{
			_files = files;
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
			if (file == null || file.Length == 0)
				return BadRequest(new { message = "沒有收到檔案" });

			if (!CntAssetUpload.HasExtension(file, allowed))
				return BadRequest(new { message = typeError });

			var url = await CntAssetUpload.UploadAsync(_files, file, "PageBlocks", HttpContext.RequestAborted);
			if (url == null)
				return StatusCode(StatusCodes.Status502BadGateway, new { message = "上傳到雲端失敗，請稍後再試" });

			return Ok(new { location = url });
		}
	}
}
