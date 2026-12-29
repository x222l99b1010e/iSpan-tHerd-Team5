using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using System.Net;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.MKT
{
	/// <summary>把目前最新的優惠寄給留下信箱的人，只寄這一次，不會存下信箱</summary>
	public class OfferMailer
	{
		private static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(10);

		private readonly LiveAdService _ads;
		private readonly IEmailSender _email;
		private readonly IMemoryCache _cache;
		private readonly FrontSite _site;
		private readonly ILogger<OfferMailer> _logger;

		public OfferMailer(LiveAdService ads, IEmailSender email, IMemoryCache cache, FrontSite site, ILogger<OfferMailer> logger)
		{
			_ads = ads;
			_email = email;
			_cache = cache;
			_site = site;
			_logger = logger;
		}

		/// <summary>安排寄信。寄信最久要半分鐘，不等寄完才回應，實際結果寫在 log</summary>
		public async Task SendAsync(string email, CancellationToken ct = default)
		{
			email = email.Trim();
			var key = "offer-mail:" + email.ToLowerInvariant();
			if (_cache.TryGetValue(key, out _)) throw new UserFacingException("這個信箱剛寄過，請 10 分鐘後再試");

			var ad = await _ads.LatestAsync(ct) ?? throw new UserFacingException("目前沒有進行中的優惠");

			// 先記下來再寄，寄送失敗也算一次，免得一直重試變成灌信
			_cache.Set(key, true, Cooldown);
			_ = DeliverAsync(email, ad.Title ?? "tHerd 最新優惠", Body(ad.Title, ad.Description, ad.ImageUrl, ad.ButtonText, LinkOf(ad.Link)));
		}

		private async Task DeliverAsync(string email, string subject, string body)
		{
			try
			{
				await _email.SendEmailAsync(email, subject, body);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "優惠信寄送失敗");
			}
		}

		/// <summary>站內路徑接上前台網址，其他只接受 http、https；都不是時信裡不放按鈕</summary>
		private string? LinkOf(string? link)
		{
			link = link?.Trim();
			if (string.IsNullOrEmpty(link) || !SafeLink.IsAllowed(link)) return null;
			return link.StartsWith('/') ? _site.Url(link) : link;
		}

		private static string Body(string? title, string? text, string? imageUrl, string? buttonText, string? link)
		{
			static string Encode(string? value) => WebUtility.HtmlEncode(value ?? "");
			var image = string.IsNullOrEmpty(imageUrl) ? "" : $"<img src='{Encode(imageUrl)}' alt='' style='max-width:100%;border-radius:12px;'/>";
			var button = string.IsNullOrEmpty(buttonText) || link == null ? "" :
				$"<p><a href='{Encode(link)}' style='display:inline-block;padding:10px 20px;border-radius:8px;background:#007083;color:#fff;text-decoration:none;'>{Encode(buttonText)}</a></p>";
			return $@"
<div style='padding:40px 0;background:#007083;font-family:Arial,Helvetica,sans-serif;'>
  <div style='max-width:600px;margin:0 auto;padding:16px 40px;background:#fff;border-radius:16px;text-align:center;'>
    <h1 style='color:#007083;font-size:26px;'>{Encode(title)}</h1>
    <p style='font-size:17px;line-height:1.8;color:#333;'>{Encode(text)}</p>
    {image}
    {button}
    <hr style='border:0;border-top:1px solid #ddd;'/>
    <p style='font-size:13px;color:#777;'>您在 tHerd 頁尾留下信箱，所以寄這封信給您。只寄這一次，不用退訂，請勿直接回覆。</p>
  </div>
</div>";
		}
	}
}
