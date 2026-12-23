using Microsoft.AspNetCore.Mvc;
using tHerdBackend.Core.ValueObjects;

namespace tHerdBackend.SharedApi.Infrastructure
{
	/// <summary>欄位沒通過檢查時的回應。我們寫的說明都是中文，框架產生的英文說明不直接給客人看</summary>
	public static class InvalidRequest
	{
		private const string Fallback = "送出的資料格式不正確";

		public static IActionResult Respond(ActionContext context)
		{
			var messages = context.ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)
				.Where(m => m.Any(c => c is >= '\u4e00' and <= '\u9fff')).Distinct().ToList();
			return new BadRequestObjectResult(ApiResponse<object>.Fail(messages.Count > 0 ? string.Join("；", messages) : Fallback));
		}
	}
}
