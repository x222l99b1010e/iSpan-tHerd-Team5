using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.CS
{
	/// <summary>一則常見問題。答案已經過濾，可以直接當 HTML 顯示</summary>
	public sealed record FaqDto(int FaqId, string Title, string CategoryName, string AnswerHtml);

	public sealed record FaqGroupDto(int CategoryId, string CategoryName, List<FaqDto> Faqs);

	public sealed record FaqCategoryDto(int CategoryId, string CategoryName);

	public class FaqFeedbackDto
	{
		[Required(ErrorMessage = "請選擇有沒有幫助")]
		public bool? IsHelpful { get; set; }

		/// <summary>沒有登入時用訪客編號分辨是不是同一個人</summary>
		[RegularExpression("^[a-f0-9]{32}$", ErrorMessage = "訪客編號不正確，請重新整理")]
		public string? GuestId { get; set; }
	}

	public class FaqQuestionDto
	{
		public string? Message { get; set; }
	}

	/// <summary>智能客服的回答：一句說明、可能有關的常見問題，找不到時帶客人去找客服人員</summary>
	public sealed record FaqReplyDto(string Text, List<FaqDto> Faqs, bool ShowContact);
}
