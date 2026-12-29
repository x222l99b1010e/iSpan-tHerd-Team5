namespace tHerdBackend.Core.Utilities
{
	/// <summary>商品搜尋的同義詞。商品名稱通常只用一種寫法，客人用另一種寫法也要找得到</summary>
	public static class SearchSynonyms
	{
		// 每多一組同義詞，寫法就變成 2～3 倍；每種寫法是一個查詢參數，太多會超過資料庫的上限
		private const int MaxWords = 24;

		// 換掉前一組之後可能會符合後一組，例如 綜合維他命 → 綜合維生素 → 複合維生素
		private static readonly string[][] Groups =
		[
			["維生素", "維他命"],
			["複合維生素", "綜合維生素", "多種維生素"],
			["氨基酸", "胺基酸"],
			["葡萄糖胺", "葡糖胺"],
			["薑黃", "姜黃"],
			["透明質酸", "玻尿酸"],
			["蔓越莓", "小紅莓"],
			["瑪卡", "瑪咖"],
			["洗髮精", "洗髮水", "洗髮露"],
			["沐浴露", "沐浴乳"],
			["護髮素", "潤髮乳"],
			["潤唇膏", "護唇膏"],
			["兒童", "小孩"],
			["嬰兒", "寶寶"]
		];

		/// <summary>原本的關鍵字，加上換成同義詞的寫法，最多 <see cref="MaxWords"/> 種</summary>
		public static List<string> Expand(string keyword)
		{
			var words = new List<string> { keyword };
			foreach (var group in Groups)
				words.AddRange(words.SelectMany(word => Replace(word, group)).Except(words).Take(MaxWords - words.Count).ToList());
			return words;
		}

		private static IEnumerable<string> Replace(string word, string[] group)
			=> group.FirstOrDefault(word.Contains) is { } used ? group.Where(other => other != used).Select(other => word.Replace(used, other)) : [];
	}
}
