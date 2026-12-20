using tHerdBackend.Core.Utilities;
using System;

namespace tHerdBackend.MKT.Rcl.Areas.MKT.Utils
{
    internal static class ColorHelper
    {
        private static readonly string[] Palette =
        {
            "#1E88E5", "#43A047", "#F4511E", "#8E24AA", "#00897B",
            "#FB8C00", "#3949AB", "#C0CA33", "#D81B60", "#6D4C41"
        };

        // 同一筆資料每次都是同一個顏色
        public static string ColorFor(int id) => Palette[Math.Abs(id % Palette.Length)];
    }

    internal static class CalendarRange
    {
        // 日曆最多一次查一年多一點的資料
        private const int MaxDays = 400;

        // FullCalendar 會帶目前畫面的 start、end；沒帶或格式不對時用前後各一個多月
        public static (DateTime From, DateTime To) Parse(string? start, string? end)
        {
            var today = TaiwanTime.Today;
            var from = DateTimeOffset.TryParse(start, out var s) ? s.DateTime.Date.AddDays(-1) : today.AddMonths(-1);
            var to = DateTimeOffset.TryParse(end, out var e) ? e.DateTime.Date.AddDays(1) : today.AddMonths(2);
            if (to <= from || (to - from).TotalDays > MaxDays) to = from.AddDays(MaxDays);
            return (from, to);
        }
    }
}
