using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace tHerdBackend.PROD.Rcl.Areas.PROD.Controllers
{
	[Area("PROD")]
	[Route("api/[area]/[controller]")]
	public class ImagesController : Controller  // 或 ControllerBase
	{
        // 只開放圖片副檔名
        private static readonly Dictionary<string, string> MimeByExt = new(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png",
            [".gif"] = "image/gif",
            [".webp"] = "image/webp",
            [".avif"] = "image/avif"
        };

        private readonly IConfiguration _cfg;

        public ImagesController(IConfiguration cfg)
        {
            _cfg = cfg;
        }

        // GET: api/PROD/Images/Image?fileName=1178_main.avif
        // 只接受單純的檔名：不能帶磁碟代號、資料夾或 ..，讀取範圍限在根目錄內
        [HttpGet("Image")]
        public IActionResult GetImage([FromQuery] string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return BadRequest("檔案名稱不可為空");

            var name = fileName.Trim();
            if (name != Path.GetFileName(name)
                || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || !MimeByExt.TryGetValue(Path.GetExtension(name), out var mime))
                return BadRequest("檔案名稱格式不正確");

            // 根目錄可在設定檔 PROD:ImageRoot 指定
            var root = Path.GetFullPath(_cfg["PROD:ImageRoot"] ?? @"C:\Images\PROD\");
            root = Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar;

            var filePath = Path.GetFullPath(Path.Combine(root, name));
            if (!filePath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                return BadRequest("檔案名稱格式不正確");

            if (!System.IO.File.Exists(filePath))
                return NotFound("找不到檔案");

            return PhysicalFile(filePath, mime);
        }
    }
}
