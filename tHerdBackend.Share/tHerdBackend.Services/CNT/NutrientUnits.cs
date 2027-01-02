namespace tHerdBackend.Services.CNT
{
	/// <summary>
	/// 營養素的單位換算。每一筆數值記著自己的單位，營養素的預設單位改了之後兩邊可能不同，要先換算才能比大小
	/// </summary>
	public static class NutrientUnits
	{
		private static readonly Dictionary<string, decimal> Micrograms = new(StringComparer.OrdinalIgnoreCase)
		{
			["g"] = 1_000_000, ["mg"] = 1_000, ["ug"] = 1
		};

		/// <summary>同一個單位的不同寫法統一成資料庫裡的寫法：IU 是 I.U.，µg、mcg 是 ug</summary>
		public static string Canonical(string? unit)
		{
			var text = unit?.Trim() ?? "";
			return text.ToLowerInvariant() switch
			{
				"iu" or "i.u." => "I.U.",
				"ug" or "µg" or "μg" or "mcg" => "ug",
				_ => text
			};
		}

		/// <summary>換成另一個單位；其中一個不是重量又不相同時沒辦法換算，是 null</summary>
		public static decimal? Convert(decimal? value, string? from, string? to)
		{
			var (source, target) = (Canonical(from), Canonical(to));
			if (source.Equals(target, StringComparison.OrdinalIgnoreCase)) return value;
			return Micrograms.TryGetValue(source, out var a) && Micrograms.TryGetValue(target, out var b) ? value * a / b : null;
		}
	}
}
