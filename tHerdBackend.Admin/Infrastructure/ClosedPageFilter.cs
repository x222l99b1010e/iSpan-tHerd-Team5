using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace tHerdBackend.Admin.Infrastructure
{
	/// <summary>
	/// 後台不使用的 Identity 內建頁面：GET、POST 都直接導走，不執行頁面本身。
	/// </summary>
	public class ClosedPageFilter : IResourceFilter
	{
		private readonly string _target;

		public ClosedPageFilter(string target) => _target = target;

		public void OnResourceExecuting(ResourceExecutingContext context)
		{
			// 查詢字串照帶（登入頁需要 returnUrl）
			context.Result = new LocalRedirectResult(_target + context.HttpContext.Request.QueryString);
		}

		public void OnResourceExecuted(ResourceExecutedContext context)
		{
		}
	}
}
