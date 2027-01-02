namespace tHerdBackend.Core.Utilities
{
	public static class Dates
	{
		/// <summary>
		/// 「到這一天為止」用的上界：下一天的 0 點。已經是最後一天（畫面上可以填 9999/12/31）就沒有下一天，是 null
		/// </summary>
		public static DateTime? DayAfter(this DateTime day) => day.Date < DateTime.MaxValue.Date ? day.Date.AddDays(1) : null;
	}
}
