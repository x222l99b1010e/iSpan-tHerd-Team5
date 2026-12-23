using tHerdBackend.Core.DTOs.MKT;

namespace tHerdBackend.Core.Interfaces.MKT
{
	/// <summary>翻牌遊戲，每人每天一局。牌面與分數都在伺服器，瀏覽器只知道翻開的牌</summary>
	public interface IMktGameService
	{
		Task<GameStateDto> GetTodayAsync(int userNumberId, CancellationToken ct = default);

		/// <summary>發牌並開始計時。今天玩過或還在玩時回傳目前的進度</summary>
		Task<GameStateDto> StartAsync(int userNumberId, CancellationToken ct = default);

		GameFlipDto Flip(int userNumberId, int index);

		/// <summary>時間到或全部配對後結算，記錄今天的分數</summary>
		Task<GameStateDto> FinishAsync(int userNumberId, CancellationToken ct = default);
	}
}
