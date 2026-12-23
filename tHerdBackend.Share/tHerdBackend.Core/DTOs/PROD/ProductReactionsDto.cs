namespace tHerdBackend.Core.DTOs.PROD
{
	/// <summary>商品的收藏數、按讚數，以及目前這位會員有沒有收藏、按讚</summary>
	public class ProductReactionsDto
	{
		public int FavoriteCount { get; set; }
		public int LikeCount { get; set; }
		public bool IsFavorited { get; set; }
		public bool IsLiked { get; set; }
	}

	/// <param name="On">true 是加上，false 是取消。送同樣的值兩次結果一樣</param>
	public record SetReactionDto(bool On);
}
