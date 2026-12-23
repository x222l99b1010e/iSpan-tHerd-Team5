namespace tHerdBackend.SharedApi.Infrastructure
{
	/// <summary>
	/// 每個回應都加上安全標頭。這個網站只提供資料，回應不該被當成網頁執行，也不該放進別人的框架。
	/// 前台網頁由另一個網站提供，那邊要自己設定（見 README）
	/// </summary>
	public static class SecurityHeaders
	{
		// 綠界電子地圖是一段會自己送出的表單，要能執行自己的程式碼、把表單送到綠界
		private const string FormPage = "frame-ancestors 'none'; base-uri 'none'";
		private const string DataOnly = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

		public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) => app.Use((context, next) =>
		{
			context.Response.OnStarting(() =>
			{
				var headers = context.Response.Headers;
				var isPage = context.Response.ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true;
				headers.ContentSecurityPolicy = isPage ? FormPage : DataOnly;
				headers.XContentTypeOptions = "nosniff";
				headers.XFrameOptions = "DENY";
				headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
				// 多數回應是會員自己的資料，不讓瀏覽器或中間的伺服器留下來
				if (headers.CacheControl.Count == 0) headers.CacheControl = "no-store";
				return Task.CompletedTask;
			});
			return next(context);
		});
	}
}
