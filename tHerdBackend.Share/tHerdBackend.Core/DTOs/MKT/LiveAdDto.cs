namespace tHerdBackend.Core.DTOs.MKT
{
	/// <summary>前台顯示的一則廣告：首頁輪播、彈出視窗或跑馬燈</summary>
	public class LiveAdDto
	{
		public int Id { get; set; }
		public string? Title { get; set; }
		public string? Description { get; set; }
		public string? ButtonText { get; set; }
		public string? ImageUrl { get; set; }
		public string? Link { get; set; }
	}
}
