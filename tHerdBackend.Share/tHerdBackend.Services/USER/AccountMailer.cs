using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using System.Net;
using tHerdBackend.Core.DTOs.USER;

namespace tHerdBackend.Services.USER
{
	/// <summary>
	/// 帳號相關的信（驗證信箱、重設密碼、帳號異動通知），前台、後台共用。
	/// 不等寄完才回應：等的話，有帳號的回應會明顯比較慢，等於洩漏帳號存不存在。實際結果寫在 log
	/// </summary>
	public class AccountMailer
	{
		private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

		/// <summary>前台登入、註冊、忘記密碼三頁的說明有寫這個次數，要一起改</summary>
		private const int MaxPerHour = 5;

		private readonly IEmailSender _email;
		private readonly IMemoryCache _cache;
		private readonly ILogger<AccountMailer> _logger;

		public AccountMailer(IEmailSender email, IMemoryCache cache, ILogger<AccountMailer> logger)
		{
			_email = email;
			_cache = cache;
			_logger = logger;
		}

		/// <summary>寄一封帶連結的信。同一個帳號的同一種信一分鐘內只寄一封、一小時最多五封，超過的不寄</summary>
		public void Send(ApplicationUser user, string subject, string message, string link, string linkText)
		{
			if (string.IsNullOrEmpty(user.Email) || !TryReserve($"{user.Id}:{subject}")) return;
			_ = SendAsync(user.Email, user.UserNumberId, subject, Greeting(user, message) +
				$"<p><a href=\"{WebUtility.HtmlEncode(link)}\">{WebUtility.HtmlEncode(linkText)}</a></p>" +
				"<p>如果不是您本人操作，請忽略這封信。</p>");
		}

		/// <summary>後台動了帳號的登入方式時通知本人</summary>
		public void Notify(ApplicationUser user, string subject, string message)
		{
			if (string.IsNullOrEmpty(user.Email)) return;
			_ = SendAsync(user.Email, user.UserNumberId, subject, Greeting(user, message) +
				"<p>如果不是您提出的要求，請馬上更改密碼，並聯絡客服。</p>");
		}

		// 信箱還沒驗證時，姓名是註冊的人隨便填的，可能拿來寄廣告給別人，信裡不帶
		private static string Greeting(ApplicationUser user, string message)
			=> $"<p>{(user.EmailConfirmed ? WebUtility.HtmlEncode($"{user.LastName}{user.FirstName} ") : "")}您好：</p><p>{WebUtility.HtmlEncode(message)}</p>";

		private sealed class Quota
		{
			public DateTime LastSent;
			public int Count;
		}

		private bool TryReserve(string key)
		{
			var quota = _cache.GetOrCreate("account-mail:" + key, entry =>
			{
				entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
				return new Quota();
			})!;
			lock (quota)
			{
				var now = DateTime.UtcNow;
				if (quota.Count >= MaxPerHour || now - quota.LastSent < Interval) return false;
				quota.LastSent = now;
				quota.Count++;
				return true;
			}
		}

		private async Task SendAsync(string email, int userNumberId, string subject, string body)
		{
			try
			{
				await _email.SendEmailAsync(email, subject, body);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "帳號信「{Subject}」寄送失敗 UserNumberId={UserNumberId}", subject, userNumberId);
			}
		}
	}
}
