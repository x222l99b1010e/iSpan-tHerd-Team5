namespace tHerdBackend.Core.DTOs.PROD
{
	public class SubmitReviewDto
	{
		public int Rating { get; set; }
		public string? Title { get; set; }
		public string? Content { get; set; }
	}
}
