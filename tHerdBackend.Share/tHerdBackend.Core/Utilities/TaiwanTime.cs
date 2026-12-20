using System;

namespace tHerdBackend.Core.Utilities
{
	/// <summary>
	/// 業務上的「現在」「今天」一律用台灣時間，不受主機時區影響
	/// </summary>
	public static class TaiwanTime
	{
		private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Taipei Standard Time");

		public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);

		public static DateTime Today => Now.Date;
	}
}
