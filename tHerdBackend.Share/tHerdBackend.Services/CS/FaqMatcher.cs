using System.Text;
using System.Text.RegularExpressions;

namespace tHerdBackend.Services.CS
{
	/// <summary>
	/// 用一句話找常見問題。中文沒有空格，把去掉口語字之後的句子每兩個字切一段來比對：
	/// 後台設定的關鍵字最重要，再來是標題、分類，最後是內文
	/// </summary>
	internal static class FaqMatcher
	{
		private const int MaxTerms = 30;
		private const int KeywordScore = 8;
		private const int TitleScore = 5;
		private const int CategoryScore = 3;
		private const int BodyScore = 1;

		// 長的在前面，「我想要」才不會先被「我想」拿掉一半
		private static readonly string[] Fillers =
		[
			"有沒有辦法", "可不可以", "為什麼", "怎麼辦", "我想要", "想請問", "有沒有", "請問", "我想", "我要", "想要", "想問", "想知道",
			"怎麼", "怎樣", "如何", "可以", "是否", "能不能", "不能", "無法", "沒辦法", "沒有", "什麼", "多少", "哪裡", "你好", "您好", "謝謝", "嗎", "呢", "啊", "呀", "喔", "哦", "吧", "的"
		];

		private static readonly Regex Words = new("[a-z0-9]+|[\u3400-\u9fff]+", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

		internal sealed record Query(string Phrase, List<string> Terms);

		/// <summary>全形轉半形、轉小寫</summary>
		public static string Normalize(string text) => text.Normalize(NormalizationForm.FormKC).ToLowerInvariant();

		public static Query Parse(string text)
		{
			var normalized = Normalize(text);
			var phrase = normalized;
			foreach (var filler in Fillers) phrase = phrase.Replace(filler, " ");
			phrase = string.Join(' ', phrase.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

			var terms = new List<string>();
			foreach (Match word in Words.Matches(phrase))
			{
				if (word.Value[0] < 0x80)
				{
					if (word.Length > 1) terms.Add(word.Value);
				}
				else if (word.Length == 1)
				{
					terms.Add(word.Value);
				}
				else
				{
					for (var i = 0; i < word.Length - 1; i++) terms.Add(word.Value.Substring(i, 2));
				}
			}
			// 單一個中文字太容易對到，有別的詞就不用它
			if (terms.Any(t => t.Length > 1)) terms.RemoveAll(t => t.Length == 1);
			return new Query(phrase, terms.Distinct().Take(MaxTerms).ToList());
		}

		/// <summary>分數越高越相關。標題和關鍵字都沒對到，內文也只提到不到一半的詞，就是 0</summary>
		public static int Score(FaqArticle article, Query query)
		{
			if (query.Terms.Count == 0) return 0;

			var score = article.Keywords.Count(k => query.Phrase.Contains(k)) * KeywordScore;
			var found = 0;
			foreach (var term in query.Terms)
			{
				var points = 0;
				if (article.Keywords.Any(k => k.Contains(term))) points += KeywordScore;
				if (article.Title.Contains(term)) points += TitleScore;
				if (article.Category.Contains(term)) points += CategoryScore;
				if (article.Body.Contains(term)) points += BodyScore;
				if (points > 0) found++;
				score += points;
			}
			if (score < TitleScore && found * 2 < query.Terms.Count) return 0;
			return query.Terms.Count > 1 && article.Title.Contains(query.Phrase) ? score + TitleScore : score;
		}
	}

	/// <summary>比對用的常見問題，文字都已經用 <see cref="FaqMatcher.Normalize"/> 處理過，內文沒有標籤</summary>
	internal sealed record FaqArticle(Core.DTOs.CS.FaqDto Faq, int CategoryId, string Title, string Category, string Body, List<string> Keywords);
}
