using System.Collections.Concurrent;
using Microsoft.AspNetCore.Identity.UI.Services;

namespace tHerdBackend.Tests.Support
{
	/// <summary>測試不寄信，只記下寄給誰、內容是什麼</summary>
	public class SentMails : IEmailSender
	{
		private readonly ConcurrentQueue<(string To, string Subject, string Body)> _mails = new();

		public Task SendEmailAsync(string email, string subject, string htmlMessage)
		{
			_mails.Enqueue((email, subject, htmlMessage));
			return Task.CompletedTask;
		}

		public List<(string To, string Subject, string Body)> To(string email) => _mails.Where(m => m.To == email).ToList();
	}
}
