using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Mail;

namespace tHerdBackend.Services.USER
{
	/// <summary>
	/// 後台、前台 API 共用的寄信服務（Gmail SMTP）：非同步送出、逾時 15 秒、暫時性錯誤重試 1 次
	/// </summary>
	public class SmtpEmailSender : IEmailSender
	{
		private const int TimeoutMs = 15_000;
		private const int MaxAttempts = 2;

		private readonly SmtpSettings _settings;
		private readonly ILogger<SmtpEmailSender> _logger;

		public SmtpEmailSender(IOptions<SmtpSettings> settings, ILogger<SmtpEmailSender> logger)
		{
			_settings = settings.Value;
			_logger = logger;
		}

		public async Task SendEmailAsync(string email, string subject, string htmlMessage)
		{
			if (string.IsNullOrWhiteSpace(email))
				throw new ArgumentException("收件人不可空白", nameof(email));

			for (var attempt = 1; ; attempt++)
			{
				try
				{
					using var mail = new MailMessage
					{
						From = new MailAddress(_settings.smtpMailAddress),
						Subject = subject,
						Body = htmlMessage,
						IsBodyHtml = true
					};
					mail.To.Add(email);

					using var client = new SmtpClient(_settings.smtpHost, _settings.smtpPort)
					{
						UseDefaultCredentials = false,
						Credentials = new NetworkCredential(_settings.smtpMailAddress, _settings.smtpMailPassword),
						EnableSsl = true,
						Timeout = TimeoutMs
					};

					using var cts = new CancellationTokenSource(TimeoutMs);
					await client.SendMailAsync(mail, cts.Token);
					return;
				}
				catch (Exception ex) when (attempt < MaxAttempts && IsTransient(ex))
				{
					_logger.LogWarning(ex, "寄信失敗，重試一次");
					await Task.Delay(1000);
				}
			}
		}

		// 逾時、連線問題、伺服器暫時無法服務才重試；帳號密碼錯誤、收件人錯誤不重試
		private static bool IsTransient(Exception ex) => ex switch
		{
			OperationCanceledException => true,
			SmtpFailedRecipientException => false,
			SmtpException s => s.StatusCode is SmtpStatusCode.ServiceNotAvailable
				or SmtpStatusCode.MailboxBusy
				or SmtpStatusCode.TransactionFailed
				or SmtpStatusCode.GeneralFailure
				|| s.InnerException is IOException or System.Net.Sockets.SocketException,
			IOException => true,
			_ => false
		};
	}
}
