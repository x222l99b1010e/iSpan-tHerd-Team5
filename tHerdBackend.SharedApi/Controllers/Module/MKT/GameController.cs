using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.Common;

namespace tHerdBackend.SharedApi.Controllers.Module.MKT
{
	/// <summary>翻牌遊戲，每人每天一局</summary>
	[ApiController]
	[Route("api/mkt/game")]
	[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
	public class GameController : ControllerBase
	{
		private readonly IMktGameService _game;
		private readonly ICurrentUserService _current;

		public GameController(IMktGameService game, ICurrentUserService current)
		{
			_game = game;
			_current = current;
		}

		[HttpGet]
		public async Task<IActionResult> GetToday(CancellationToken ct)
			=> Ok(ApiResponse<GameStateDto>.Ok(await _game.GetTodayAsync(_current.GetRequiredUserNumberId(), ct)));

		[HttpPost("start")]
		public async Task<IActionResult> Start(CancellationToken ct)
			=> Ok(ApiResponse<GameStateDto>.Ok(await _game.StartAsync(_current.GetRequiredUserNumberId(), ct)));

		[HttpPost("flip/{index:int}")]
		public IActionResult Flip(int index)
			=> Ok(ApiResponse<GameFlipDto>.Ok(_game.Flip(_current.GetRequiredUserNumberId(), index)));

		[HttpPost("finish")]
		public async Task<IActionResult> Finish(CancellationToken ct)
			=> Ok(ApiResponse<GameStateDto>.Ok(await _game.FinishAsync(_current.GetRequiredUserNumberId(), ct)));
	}
}
