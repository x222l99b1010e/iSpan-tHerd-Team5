using System.Text.Json.Serialization;

namespace tHerdBackend.Core.DTOs.MKT
{
	/// <summary>活動、優惠券、廣告現在有沒有在進行。每一筆只會是其中一種：停用 > 已結束 > 即將開始 > 進行中</summary>
	public static class MktStates
	{
		public const string Active = "active";
		public const string Upcoming = "upcoming";
		public const string Ended = "ended";
		public const string Disabled = "disabled";
		public const string All = "all";

		public static readonly IReadOnlyList<(string Value, string Text)> Tabs =
			[(Active, "進行中"), (Upcoming, "即將開始"), (Ended, "已結束"), (Disabled, "停用"), (All, "全部")];
	}

	public class MktFilter
	{
		public string? Tab { get; set; }
		public string? Keyword { get; set; }
	}

	/// <summary>三個清單共用的欄位</summary>
	public abstract class MktRowDto
	{
		public int Id { get; set; }
		public string Name { get; set; } = string.Empty;
		public DateTime StartDate { get; set; }
		public DateTime? EndDate { get; set; }

		[JsonIgnore]
		public bool Enabled { get; set; }

		public string State { get; set; } = string.Empty;
	}

	public class CampaignRowDto : MktRowDto
	{
		public string? Description { get; set; }
		public int CouponCount { get; set; }
	}

	public class CouponRowDto : MktRowDto
	{
		public string Code { get; set; } = string.Empty;
		public string Campaign { get; set; } = string.Empty;

		/// <summary>限定的會員等級；空的是所有會員</summary>
		public List<string> Ranks { get; set; } = [];

		public string? Threshold { get; set; }
		public decimal? Amount { get; set; }
		public decimal? Percent { get; set; }
		public int LeftQty { get; set; }
		public int TotQty { get; set; }
	}

	public class AdRowDto : MktRowDto
	{
		public string Type { get; set; } = string.Empty;
		public string? ImageUrl { get; set; }
		public string? Link { get; set; }
	}

	/// <summary>月曆上的一條。End 不含當天；沒有結束日的畫到查詢範圍的最後一天</summary>
	public record MktEventDto(int Id, string Title, string Start, string End, string State);
}
