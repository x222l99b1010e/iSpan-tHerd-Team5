using System.Text.RegularExpressions;
using tHerdBackend.Core.DTOs.Chat;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Services.CS
{
	/// <summary>
	/// 智慧客服邏輯（清除語助詞 + 多關鍵字搜尋）。
	/// 訊息最多 MaxMessageLength 字、最多查 MaxKeywords 個關鍵字，避免一則訊息打很多次資料庫。
	/// </summary>
	public class ChatService : IChatService
	{
		public const int MaxMessageLength = 200;
		public const int MaxKeywords = 5;

		private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
		private static readonly string[] Separators = { " ", "、", "和", "與", "還有", "想", "請問", "我想" };

		private readonly IFaqRepository _faqRepo;

		public ChatService(IFaqRepository faqRepo)
		{
			_faqRepo = faqRepo;
		}

		public async Task<ChatResponse> GetSmartReplyAsync(string msg)
		{
			if (string.IsNullOrWhiteSpace(msg))
			{
				return new ChatResponse
				{
					Type = "text",
					Content = "請輸入您想詢問的問題喔 😊"
				};
			}

			msg = msg.Trim();
			if (msg.Length > MaxMessageLength)
			{
				return new ChatResponse
				{
					Type = "text",
					Content = $"問題請簡短描述（最多 {MaxMessageLength} 字），或直接聯絡客服人員喔。"
				};
			}

			// Step 1. 預處理輸入（清除語助詞、符號）
			msg = Regex.Replace(msg, "[呢嗎啊呀的喔哦～!！,.。？?]", "", RegexOptions.None, RegexTimeout);
			msg = Regex.Replace(msg, @"\s+", " ", RegexOptions.None, RegexTimeout);

			// Step 2. 切割多關鍵字（空白或常見連接詞），去重複、最多 MaxKeywords 個
			var keywords = msg.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
							  .Distinct()
							  .Take(MaxKeywords);

			// Step 3. 依序查詢（命中即回傳）
			foreach (var kw in keywords)
			{
				var faq = await _faqRepo.SearchByKeywordAsync(kw);
				if (faq != null)
				{
					return new ChatResponse
					{
						Type = "faq",
						Title = faq.Title,
						Content = HtmlWhitelist.Sanitize(faq.AnswerHtml) // 前台用 v-html 顯示
					};
				}
			}

			// Step 4. 若包含人工關鍵詞 → 引導轉客服
			if (Regex.IsMatch(msg, "(人工|真人|聯絡客服)", RegexOptions.None, RegexTimeout))
			{
				return new ChatResponse
				{
					Type = "ticket",
					Content = "我已將您的需求轉交客服人員，請點擊下方前往聯絡我們。",
					Link = "/cs/ticket"
				};
			}

			// Step 5. 若都找不到 → 提示使用者
			return new ChatResponse
			{
				Type = "text",
				Content = "目前找不到相關的常見問題 😢 您可以試著換個說法，或直接聯絡客服人員喔。"
			};
		}
	}
}
