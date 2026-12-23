using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.MKT
{
	public class MktGameService : IMktGameService
	{
		private const int PairCount = 10;
		private static readonly TimeSpan PlayTime = TimeSpan.FromSeconds(30);

		// 時間快到時送出的翻牌，不能因為網路慢就不算
		private static readonly TimeSpan NetworkDelay = TimeSpan.FromSeconds(2);

		// 只翻開一張時，畫面 3 秒後會自動蓋回去
		private static readonly TimeSpan SingleCardTime = TimeSpan.FromSeconds(3) + NetworkDelay;

		private readonly tHerdDBContext _db;
		private readonly IMktCouponService _coupons;
		private readonly IMemoryCache _cache;

		public MktGameService(tHerdDBContext db, IMktCouponService coupons, IMemoryCache cache)
		{
			_db = db;
			_coupons = coupons;
			_cache = cache;
		}

		/// <summary>進行中的一局。同一個人可能同時送出好幾次翻牌，讀寫都要先鎖</summary>
		private sealed class Game
		{
			private readonly int[] _deck;
			private readonly bool[] _matched = new bool[PairCount * 2];
			private readonly DateTime _startedAt = DateTime.UtcNow;
			private int? _first;
			private DateTime _firstAt;

			public Game()
			{
				_deck = Enumerable.Range(1, PairCount).SelectMany(image => new[] { image, image }).ToArray();
				RandomNumberGenerator.Shuffle<int>(_deck);
			}

			private TimeSpan Elapsed => DateTime.UtcNow - _startedAt;
			private int Score => _matched.Count(m => m) / 2;

			/// <summary>可以結算的分數；還在玩時是 null</summary>
			public int? FinalScore
			{
				get { lock (_deck) return Score == PairCount || Elapsed >= PlayTime ? Score : null; }
			}

			public GameStateDto State()
			{
				lock (_deck)
				{
					return new GameStateDto
					{
						Status = GameStateDto.Playing,
						SecondsLeft = Math.Max(0, (PlayTime - Elapsed).TotalSeconds),
						Score = Score,
						Cards = _deck.Select((image, index) => _matched[index] ? image : (int?)null).ToArray()
					};
				}
			}

			public GameFlipDto Flip(int index)
			{
				lock (_deck)
				{
					if (index < 0 || index >= _deck.Length) throw new UserFacingException("沒有這張牌");
					if (Elapsed > PlayTime + NetworkDelay) throw new UserFacingException("時間到了");
					if (_matched[index]) throw new UserFacingException("這張牌已經配對了");

					var result = new GameFlipDto { Image = _deck[index] };
					if (_first is { } first && first != index && DateTime.UtcNow - _firstAt <= SingleCardTime)
					{
						result.PairIndex = first;
						result.IsMatch = _deck[first] == _deck[index];
						_matched[first] = _matched[index] = result.IsMatch;
						_first = null;
					}
					else
					{
						_first = index;
						_firstAt = DateTime.UtcNow;
					}
					result.Score = Score;
					result.IsClear = result.Score == PairCount;
					return result;
				}
			}
		}

		private static string CacheKey(int userNumberId) => $"memory-game:{userNumberId}";

		private Game? Current(int userNumberId) => _cache.Get<Game>(CacheKey(userNumberId));

		public async Task<GameStateDto> GetTodayAsync(int userNumberId, CancellationToken ct = default)
		{
			if (await FinishedAsync(userNumberId, ct) is { } finished) return finished;
			var game = Current(userNumberId);
			if (game == null) return new GameStateDto { PlaySeconds = (int)PlayTime.TotalSeconds };
			// 上次離開時還沒結算，時間已經過了
			return game.FinalScore == null ? game.State() : await FinishAsync(userNumberId, ct);
		}

		public async Task<GameStateDto> StartAsync(int userNumberId, CancellationToken ct = default)
		{
			var today = await GetTodayAsync(userNumberId, ct);
			if (today.Status != GameStateDto.Ready) return today;

			var game = new Game();
			// 留到當天結束，關掉頁面再回來也還是同一局
			var untilMidnight = TaiwanTime.Today.AddDays(1) - TaiwanTime.Now;
			_cache.Set(CacheKey(userNumberId), game, untilMidnight + PlayTime * 2);
			return game.State();
		}

		public GameFlipDto Flip(int userNumberId, int index)
			=> (Current(userNumberId) ?? throw new UserFacingException("這一局已經結束，請重新整理")).Flip(index);

		public async Task<GameStateDto> FinishAsync(int userNumberId, CancellationToken ct = default)
		{
			if (await FinishedAsync(userNumberId, ct) is { } finished) return finished;
			var game = Current(userNumberId) ?? throw new UserFacingException("找不到這一局，請重新整理再開始");
			var score = game.FinalScore ?? throw new UserFacingException("這一局還沒結束");

			var rewards = await _db.MktCoupons.Where(c => c.CouponName.Contains("翻牌遊戲獎勵")).Select(c => new { c.CouponName, c.CouponCode, c.DiscountAmount }).ToListAsync(ct);
			_db.MktGameRecords.Add(new MktGameRecord
			{
				UserNumberId = userNumberId,
				Score = score,
				CouponAmount = (int)(rewards.Find(c => MktCouponService.IsGameReward(c.CouponName, c.CouponCode, score))?.DiscountAmount ?? 0),
				PlayedDate = DateOnly.FromDateTime(TaiwanTime.Today),
				CreatedDate = TaiwanTime.Now
			});
			try
			{
				await _db.SaveChangesAsync(ct);
			}
			catch (DbUpdateException)
			{
				// 同時送出兩次結算時，會員加日期的唯一索引會擋下第二筆，用已經存好的那一筆
				_db.ChangeTracker.Clear();
				if (await FinishedAsync(userNumberId, ct) is not { } saved) throw;
				return saved;
			}
			_cache.Remove(CacheKey(userNumberId));
			return (await FinishedAsync(userNumberId, ct))!;
		}

		/// <summary>今天已經玩過的成績；還沒玩過是 null</summary>
		private async Task<GameStateDto?> FinishedAsync(int userNumberId, CancellationToken ct)
		{
			var today = DateOnly.FromDateTime(TaiwanTime.Today);
			var score = await _db.MktGameRecords.Where(r => r.UserNumberId == userNumberId && r.PlayedDate == today).Select(r => (int?)r.Score).FirstOrDefaultAsync(ct);
			if (score == null) return null;
			return new GameStateDto
			{
				Status = GameStateDto.Finished,
				Score = score.Value,
				Reward = (await _coupons.GetClaimableAsync(userNumberId, ct)).Find(c => MktCouponService.IsGameReward(c.CouponName, c.CouponCode, score.Value))
			};
		}
	}
}
