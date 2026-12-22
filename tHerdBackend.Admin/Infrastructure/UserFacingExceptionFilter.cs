using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Exceptions;

namespace tHerdBackend.Admin.Infrastructure
{
	/// <summary>
	/// 服務丟出 UserFacingException（可以直接給使用者看的錯誤）時，背景請求回 400 與訊息。
	/// 其他例外不在這裡處理，由全站錯誤頁與紀錄接手。
	/// </summary>
	public class UserFacingExceptionFilter : IExceptionFilter
	{
		public void OnException(ExceptionContext context)
		{
			if (context.Exception is not UserFacingException exception) return;
			if (context.HttpContext.Request.Headers.XRequestedWith != "XMLHttpRequest") return;

			context.Result = new BadRequestObjectResult(new
			{
				success = false,
				message = exception.Message,
				errors = exception.Field == null ? null : new[] { new FieldError(exception.Field, exception.Message) }
			});
			context.ExceptionHandled = true;
		}
	}
}
