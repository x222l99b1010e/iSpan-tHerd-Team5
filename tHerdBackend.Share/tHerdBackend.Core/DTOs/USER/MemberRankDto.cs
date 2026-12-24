using tHerdBackend.Core.DTOs.MKT;

namespace tHerdBackend.Core.DTOs.USER;

/// <summary>一個會員等級。一年內消費滿 UpgradeAmount 就升級；有效期的最後一年滿 RenewalAmount 再延一年</summary>
public record RankLevelDto(string RankId, string Name, decimal UpgradeAmount, decimal RenewalAmount);

/// <summary>會員目前的等級與有效期限；最低一級沒有期限</summary>
public record RankStanding(string RankId, DateOnly? ExpireDate);

/// <summary>會員中心看到的等級</summary>
public class MyRankDto
{
	public string RankId { get; set; } = "";
	public DateOnly? ExpireDate { get; set; }

	/// <summary>Spent 是哪一年的消費</summary>
	public int Year { get; set; }

	/// <summary>今年已完成訂單的小計減折扣，不含運費，退款的扣掉</summary>
	public decimal Spent { get; set; }

	/// <summary>由低到高</summary>
	public List<RankLevelDto> Levels { get; set; } = [];

	/// <summary>現在可以領的等級限定優惠券</summary>
	public List<RankOfferDto> Offers { get; set; } = [];
}

/// <summary>等級異動紀錄的一列</summary>
public record RankHistoryDto(DateTime CreatedDate, string From, string To, DateOnly? ExpireDate, string Reason, decimal Amount);

/// <summary>等級異動的原因（USER_MemberRankHistory.Reason）</summary>
public static class RankChangeReasons
{
	public const string Initial = "initial";
	public const string Upgrade = "upgrade";
	public const string Renew = "renew";
	public const string Downgrade = "downgrade";
	public const string Revoke = "revoke";

	public static string Text(string reason) => reason switch
	{
		Initial => "制度上線時的起始等級",
		Upgrade => "今年消費達到升級金額",
		Renew => "到期，達到保級金額",
		Downgrade => "到期，沒有達到保級金額",
		Revoke => "退貨或退款後，今年消費不到升級金額",
		_ => reason
	};
}
