using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.ValueObjects;

namespace tHerdBackend.SharedApi.Infrastructure
{
	/// <summary>預期內的錯誤統一回 400 與可以直接顯示的訊息，控制器不用各自捕捉</summary>
	public class UserFacingExceptionFilter : IExceptionFilter
	{
		public void OnException(ExceptionContext context)
		{
			if (context.Exception is not UserFacingException error) return;
			context.Result = new BadRequestObjectResult(ApiResponse<object>.Fail(error.Message));
			context.ExceptionHandled = true;
		}
	}
}
