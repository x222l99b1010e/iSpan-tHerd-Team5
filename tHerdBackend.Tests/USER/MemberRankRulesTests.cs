using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Services.USER;

namespace tHerdBackend.Tests.USER
{
	/// <summary>會員等級怎麼升降，不碰資料庫</summary>
	public class MemberRankRulesTests
	{
		private const string Basic = "一般", Bronze = "青銅", Silver = "白銀", Gold = "黃金", Diamond = "鑽石";

		private static readonly List<RankLevelDto> Levels =
		[
			new(Basic, Basic, 0, 0), new(Bronze, Bronze, 1000, 700), new(Silver, Silver, 3000, 2000), new(Gold, Gold, 15000, 10000), new(Diamond, Diamond, 50000, 35000)
		];

		private static RankStanding Until(string rank, int year) => new(rank, new DateOnly(year, 12, 31));
		private static readonly RankStanding Lowest = new(Basic, null);

		[Theory]
		[InlineData(999, null)]
		[InlineData(1000, Bronze)]
		[InlineData(14999, Silver)]
		[InlineData(15000, Gold)]
		[InlineData(80000, Diamond)]
		public void 今年消費滿升級金額就升級可以跳級(int spent, string? reached)
		{
			var change = MemberRankRules.OnSpent(Levels, Lowest, Lowest, spent, 2027);

			Assert.Equal(reached == null ? null : new RankChange(Lowest, Until(reached, 2028), RankChangeReasons.Upgrade, spent), change);
		}

		[Fact]
		public void 今年消費比現有等級低時不會提早降級()
		{
			var gold = Until(Gold, 2028);

			Assert.Null(MemberRankRules.OnSpent(Levels, gold, gold, 0, 2027));
			Assert.Null(MemberRankRules.OnSpent(Levels, gold, gold, 15000, 2027));
		}

		[Fact]
		public void 退款後不到升級金額會退回今年升級之前的等級()
		{
			var silver = Until(Silver, 2027);
			var diamond = Until(Diamond, 2028);

			Assert.Equal((Until(Gold, 2028), RankChangeReasons.Revoke), After(20000));
			Assert.Equal((silver, RankChangeReasons.Revoke), After(0));

			(RankStanding, string) After(decimal spent)
			{
				var change = MemberRankRules.OnSpent(Levels, diamond, silver, spent, 2027)!;
				return (change.To, change.Reason);
			}
		}

		[Theory]
		[InlineData(Gold, 10000, Gold, RankChangeReasons.Renew)]
		[InlineData(Gold, 9999, Silver, RankChangeReasons.Downgrade)]
		[InlineData(Diamond, 0, Gold, RankChangeReasons.Downgrade)]
		public void 到期時滿保級金額再延一年沒有滿就降一級(string rank, int spent, string expected, string reason)
		{
			var change = MemberRankRules.OnExpired(Levels, Until(rank, 2027), spent);

			Assert.Equal((Until(expected, 2028), reason), (change.To, change.Reason));
		}

		[Fact]
		public void 降到最低一級就沒有期限()
			=> Assert.Equal(Lowest, MemberRankRules.OnExpired(Levels, Until(Bronze, 2027), 699).To);
	}
}
