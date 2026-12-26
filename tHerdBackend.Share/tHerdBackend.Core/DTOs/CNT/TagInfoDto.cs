namespace tHerdBackend.Core.DTOs.CNT
{
	public class TagInfoDto
	{
		public int TagId { get; set; }
		public string TagName { get; set; } = "";
	}

	/// <summary>文章上的標籤</summary>
	public class ArticleTagDto : TagInfoDto
	{
		/// <summary>有上架中的商品才能按，按下去才不會是空的</summary>
		public bool HasProducts { get; set; }
	}
}
