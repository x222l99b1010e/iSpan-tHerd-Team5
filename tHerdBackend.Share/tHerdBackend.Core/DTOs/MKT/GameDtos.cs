namespace tHerdBackend.Core.DTOs.MKT
{
	/// <summary>翻牌遊戲今天的進度</summary>
	public class GameStateDto
	{
		public const string Ready = "ready";
		public const string Playing = "playing";
		public const string Finished = "finished";

		public string Status { get; set; } = Ready;
		public int PlaySeconds { get; set; }
		public double SecondsLeft { get; set; }
		public int Score { get; set; }

		/// <summary>每個位置的圖案編號，還沒配對成功的是 null</summary>
		public int?[] Cards { get; set; } = [];

		/// <summary>和今天分數對應的券；沒有分數，或是券發完了是 null</summary>
		public MemberCouponDto? Reward { get; set; }
	}

	/// <summary>翻一張牌的結果</summary>
	public class GameFlipDto
	{
		public int Image { get; set; }

		/// <summary>和這張一起比對的牌；這是第一張時是 null</summary>
		public int? PairIndex { get; set; }

		/// <summary>那一張的圖案。畫面可能已經把它蓋回去，或是沒收到上一次的回應</summary>
		public int? PairImage { get; set; }

		/// <summary>只翻開這一張時，畫面幾秒後蓋回去</summary>
		public int OpenSeconds { get; set; }

		public bool IsMatch { get; set; }
		public int Score { get; set; }

		/// <summary>全部配對完成</summary>
		public bool IsClear { get; set; }
	}
}
