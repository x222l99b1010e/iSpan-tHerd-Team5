using tHerdBackend.Core.DTOs.USER;

namespace tHerdBackend.Services.USER
{
	/// <summary>一次等級異動。Amount 是計算時採用的消費金額</summary>
	public record RankChange(RankStanding From, RankStanding To, string Reason, decimal Amount);

	/// <summary>
	/// 會員等級怎麼升降，只算結果、不碰資料庫。levels 由低到高。
	/// 今年消費滿升級金額馬上升，有效到隔年年底；有效期最後一年滿保級金額再延一年，沒滿就降一級
	/// </summary>
	public static class MemberRankRules
	{
		/// <summary>等級在第幾級；停用或找不到的等級當成最低一級</summary>
		public static int IndexOf(IReadOnlyList<RankLevelDto> levels, string rankId)
		{
			for (var index = levels.Count - 1; index > 0; index--)
				if (levels[index].RankId == rankId) return index;
			return 0;
		}

		/// <summary>有效期限過了：依到期那一年的消費決定再延一年或降一級</summary>
		public static RankChange OnExpired(IReadOnlyList<RankLevelDto> levels, RankStanding now, decimal spent)
		{
			var index = IndexOf(levels, now.RankId);
			var renewed = index > 0 && spent >= levels[index].RenewalAmount;
			var to = StandingOf(levels, renewed ? index : Math.Max(index - 1, 0), now.ExpireDate!.Value.Year + 1);
			return new RankChange(now, to, renewed ? RankChangeReasons.Renew : RankChangeReasons.Downgrade, spent);
		}

		/// <summary>
		/// 今年的消費有變動；等級不用變時是 null。
		/// yearStart 是今年升級之前的等級：消費因為退款變少時，最多退回這裡
		/// </summary>
		public static RankChange? OnSpent(IReadOnlyList<RankLevelDto> levels, RankStanding now, RankStanding yearStart, decimal spent, int year)
		{
			var reached = levels.Count - 1;
			while (reached > 0 && spent < levels[reached].UpgradeAmount) reached--;

			var to = reached > IndexOf(levels, yearStart.RankId) ? StandingOf(levels, reached, year + 1) : yearStart;
			if (to == now) return null;
			var isUpgrade = IndexOf(levels, to.RankId) > IndexOf(levels, now.RankId);
			return new RankChange(now, to, isUpgrade ? RankChangeReasons.Upgrade : RankChangeReasons.Revoke, spent);
		}

		private static RankStanding StandingOf(IReadOnlyList<RankLevelDto> levels, int index, int untilYear)
			=> new(levels[index].RankId, index == 0 ? null : new DateOnly(untilYear, 12, 31));
	}
}
