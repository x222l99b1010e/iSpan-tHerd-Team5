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

	/// <summary>
	/// 後台不開放的內建帳號頁：帳號由管理者建立（Email 直接視為已驗證）；個人資料、信箱、密碼在「個人資料」頁維護。
	/// 這些頁面由 Identity 套件提供，專案裡沒有檔案，所以一定要留在這份清單
	/// </summary>
	public static class ClosedIdentityPages
	{
		public static readonly IReadOnlyList<(string Page, string Target)> All =
		[
			("/Account/Login", "/Identity/Account/AdminLogin"),
			("/Account/ExternalLogin", "/Identity/Account/AdminLogin"),
			("/Account/ConfirmEmail", "/Identity/Account/AdminLogin"),
			("/Account/ConfirmEmailChange", "/Identity/Account/AdminLogin"),
			("/Account/ResendEmailConfirmation", "/Identity/Account/AdminLogin"),
			("/Account/Register", "/Identity/Account/AdminLogin"),
			("/Account/RegisterConfirmation", "/Identity/Account/AdminLogin"),
			("/Account/Manage/Index", "/USER/Me/Index"),
			("/Account/Manage/Email", "/USER/Me/Index"),
			("/Account/Manage/ChangePassword", "/USER/Me/Index"),
			("/Account/Manage/SetPassword", "/USER/Me/Index"),
			("/Account/Manage/ExternalLogins", "/USER/Me/Index"),
			("/Account/Manage/PersonalData", "/USER/Me/Index"),
			("/Account/Manage/DownloadPersonalData", "/USER/Me/Index"),
			// 套件版不用輸入密碼就能停用雙因素驗證，換驗證器在設定頁做
			("/Account/Manage/ResetAuthenticator", "/Identity/Account/Manage/EnableAuthenticator"),
			// 自行刪除帳號沒有任何保護（唯一的超級管理員也能刪掉自己）
			("/Account/Manage/DeletePersonalData", "/USER/Me/Index"),
		];
	}
}
