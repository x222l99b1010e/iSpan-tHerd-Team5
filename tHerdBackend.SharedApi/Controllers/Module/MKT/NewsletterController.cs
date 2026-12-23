using tHerdBackend.Infra.Helpers;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using tHerdBackend.Core.Interfaces.SYS;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common;
using tHerdBackend.SharedApi.Infrastructure;

namespace tHerdBackend.SharedApi.Controllers.Module.MKT
{
    [ApiController]
    [Route("api/mkt/[controller]")]
    public class NewsletterController : ControllerBase
    {
        private readonly IEmailSender _emailSender;
        private readonly tHerdDBContext _db;
        private readonly ISysAssetFileService _fileService;
        private readonly IDistributedCache _cache;
        private readonly ILogger<NewsletterController> _logger;
        private readonly FrontSite _site;

        // 同一個信箱 10 分鐘內只寄一次；同一個 IP 一小時最多 5 次
        private static readonly TimeSpan EmailCooldown = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan IpWindow = TimeSpan.FromHours(1);
        private const int MaxPerIpPerWindow = 5;

        public NewsletterController(IEmailSender emailSender, tHerdDBContext db, ISysAssetFileService fileService,
            IDistributedCache cache, ILogger<NewsletterController> logger, FrontSite site)
        {
            _emailSender = emailSender;
            _db = db;
            _fileService = fileService;
            _cache = cache;
            _logger = logger;
            _site = site;
        }

        [HttpPost("subscribe")]
        [EnableRateLimiting(RateLimits.Mail)]
        public async Task<IActionResult> Subscribe([FromBody] SubscribeDto dto)
        {
            var email = dto?.Email?.Trim();
            if (string.IsNullOrEmpty(email))
                return BadRequest(new { ok = false, message = "Email 不可為空" });
            if (email.Length > 254 || !new EmailAddressAttribute().IsValid(email))
                return BadRequest(new { ok = false, message = "Email 格式不正確" });

            // 限速：避免被拿來大量寄信
            var emailKey = $"newsletter:email:{email.ToLowerInvariant()}";
            if (!string.IsNullOrEmpty(await _cache.GetStringAsync(emailKey)))
                return StatusCode(StatusCodes.Status429TooManyRequests, new { ok = false, message = "這個信箱剛寄過，請稍後再試" });

            var ipKey = $"newsletter:ip:{HttpContext.Connection.RemoteIpAddress}";
            var ipCount = int.TryParse(await _cache.GetStringAsync(ipKey), out var n) ? n : 0;
            if (ipCount >= MaxPerIpPerWindow)
                return StatusCode(StatusCodes.Status429TooManyRequests, new { ok = false, message = "訂閱次數過多，請稍後再試" });

            // ✅ 撈出目前最新上架的廣告
            var ad = await _db.MktAds
                .WhereLive(DateTime.Now)
                .Where(a => a.AdType == "Carousel")
                .OrderByDescending(a => a.StartDate)
                .FirstOrDefaultAsync();

            if (ad == null)
                return Ok(new { ok = false, message = "目前沒有廣告內容可寄送" });

            // ✅ 取得圖片 URL
            string imageUrl = string.Empty;
            if (ad.ImgId.HasValue)
            {
                var file = await _fileService.GetFileById(ad.ImgId.Value);
                if (file != null && !string.IsNullOrEmpty(file.FileUrl))
                {
                    var baseUrl = $"{Request.Scheme}://{Request.Host}";
                    var src = file.FileUrl.StartsWith("http") ? file.FileUrl : baseUrl + file.FileUrl;
                    imageUrl = $"<img src='{WebUtility.HtmlEncode(src)}' alt='{WebUtility.HtmlEncode(ad.Title)}' style='display:block;max-width:100%;border-radius:12px;margin-top:12px;'/>";
                }
            }

            // ✅ 加入按鈕（如果有設定）
            string buttonHtml = string.Empty;
            var buttonLink = ToMailLink(ad.ButtonLink);
            if (!string.IsNullOrEmpty(ad.ButtonText) && buttonLink != null)
            {
                buttonHtml = $@"
                <div style='margin-top:20px;'>
                    <a href='{WebUtility.HtmlEncode(buttonLink)}' target='_blank' 
                       style='display:inline-block;background-color:#007083;color:white;
                              text-decoration:none;padding:10px 20px;border-radius:8px;'>
                        {WebUtility.HtmlEncode(ad.ButtonText)}
                    </a>
                </div>";
            }

            
            // ✅ 組信件 HTML 內容（tHerd 品牌風格）
            var subject = ad.Title;
            

            var html = $@"
<div style='background-color:rgb(0,112,131); padding:40px 0; font-family:Arial, Helvetica, sans-serif;'>
  <div style='background-color:#ffffff; max-width:680px; margin:0 auto; border-radius:16px; overflow:hidden; box-shadow:0 6px 18px rgba(0,0,0,0.15);'>

    
    <!-- 標題 -->
    <div style='padding:16px 40px 0 40px; text-align:center;'>
      <h1 style='color:rgb(0,112,131); font-size:28px; margin-bottom:12px;'>{WebUtility.HtmlEncode(ad.Title)}</h1>
    </div>

    <!-- 內文 -->
    <div style='padding:0 40px 20px 40px; text-align:center;'>
      <p style='font-size:18px; line-height:1.8; color:#333333; margin-bottom:20px;'>
        {WebUtility.HtmlEncode(ad.Content)}
      </p>
    </div>

    <!-- 廣告圖片 -->
    <div style='text-align:center; padding:0 20px 24px 20px;'>
      {imageUrl}
    </div>


    <!-- 分隔線 -->
    <hr style='margin:0 40px; border:0; border-top:1px solid #ddd;' />

    <!-- Footer -->
    <div style='text-align:center; padding:20px 40px 30px 40px; font-size:13px; color:#777;'>
      <p>此信件由 <strong style='color:rgb(0,112,131);'>tHerd</strong> 自動寄出，請勿直接回覆。</p>
      <p style='margin-top:6px;'>© 2025 tHerd, All rights reserved.</p>
    </div>

  </div>
</div>";


            // 先記下次數再寄，寄信失敗也算一次，避免重試灌信
            await _cache.SetStringAsync(emailKey, "1", new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = EmailCooldown });
            await _cache.SetStringAsync(ipKey, (ipCount + 1).ToString(), new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = IpWindow });

            // ✅ 寄出信件
            try
            {
                await _emailSender.SendEmailAsync(email, subject, html);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Newsletter email failed");
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { ok = false, message = "電子報寄送失敗，請稍後再試" });
            }

            return Ok(new { ok = true, message = "電子報已寄出，請查收信箱。" });
        }

        // 信件裡的按鈕連結：http(s) 網址照用；站內路徑（/ 開頭）接上前台網址；其他（javascript: 等）不放按鈕
        private string? ToMailLink(string? link)
        {
            if (string.IsNullOrWhiteSpace(link)) return null;
            link = link.Trim();
            if (Uri.TryCreate(link, UriKind.Absolute, out var abs))
                return abs.Scheme == Uri.UriSchemeHttp || abs.Scheme == Uri.UriSchemeHttps ? abs.ToString() : null;
            if (link.StartsWith("/") && !link.StartsWith("//") && !link.StartsWith("/\\"))
                return _site.Url(link);
            return null;
        }

        public class SubscribeDto
        {
            public string Email { get; set; }
        }
    }
}
