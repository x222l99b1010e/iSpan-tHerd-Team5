using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.MKT
{
	/// <summary>翻牌遊戲：一天一局，成績只能由伺服器算</summary>
	[Collection(DatabaseCollection.Name)]
	public class GameTests(TestDatabase database)
	{
		private const int CardCount = 20;
		private const int FullScore = CardCount / 2;

		private readonly TestData _data = new(database);

		[Fact]
		public async Task 全部配對完成就能結算而且當天不能再玩()
		{
			var member = await _data.MemberAsync();
			await ClearAsync(member);

			await using var scope = database.NewScope();
			var game = scope.Get<IMktGameService>();
			var result = await game.FinishAsync(member);

			Assert.Equal((GameStateDto.Finished, FullScore), (result.Status, result.Score));
			Assert.Equal(GameStateDto.Finished, (await game.StartAsync(member)).Status);
			Assert.Equal(FullScore, await scope.Db.MktGameRecords.Where(r => r.UserNumberId == member).Select(r => r.Score).SingleAsync());
		}

		[Fact]
		public async Task 同時送出兩次結算只留一筆成績()
		{
			var member = await _data.MemberAsync();
			await ClearAsync(member);

			await Concurrently.RunAsync(database, 4, (scope, _) => scope.Get<IMktGameService>().FinishAsync(member));

			await using var check = database.NewScope();
			Assert.Equal(1, await check.Db.MktGameRecords.CountAsync(r => r.UserNumberId == member));
		}

		[Fact]
		public async Task 還在玩的時候不能結算()
		{
			var member = await _data.MemberAsync();
			await using var scope = database.NewScope();
			var game = scope.Get<IMktGameService>();
			await game.StartAsync(member);

			await Assert.ThrowsAsync<UserFacingException>(() => game.FinishAsync(member));

			Assert.False(await scope.Db.MktGameRecords.AnyAsync(r => r.UserNumberId == member));
		}

		/// <summary>先翻過一輪記住圖案，再把剩下的一對一對翻開</summary>
		private async Task ClearAsync(int member)
		{
			await using var scope = database.NewScope();
			var game = scope.Get<IMktGameService>();
			await game.StartAsync(member);

			var images = new int[CardCount];
			var matched = new HashSet<int>();
			for (var i = 0; i < CardCount; i++)
			{
				var flip = game.Flip(member, i);
				images[i] = flip.Image;
				if (flip.IsMatch) matched.UnionWith([i, flip.PairIndex!.Value]);
			}
			foreach (var pair in Enumerable.Range(0, CardCount).Where(i => !matched.Contains(i)).GroupBy(i => images[i]))
				foreach (var index in pair) game.Flip(member, index);
		}
	}
}
