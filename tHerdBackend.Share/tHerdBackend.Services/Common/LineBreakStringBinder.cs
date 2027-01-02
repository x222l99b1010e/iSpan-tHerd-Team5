using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;
using Microsoft.Extensions.Logging;

namespace tHerdBackend.Services.Common
{
	/// <summary>
	/// 表單送上來的文字，換行統一成一個字元。瀏覽器送 multipart 表單時換行是兩個字元（CRLF），
	/// 欄位上的字數限制卻只算一個，畫面顯示沒超過、送出卻被擋
	/// </summary>
	public sealed class LineBreakStringBinder : IModelBinder, IModelBinderProvider
	{
		public IModelBinder? GetBinder(ModelBinderProviderContext context)
		{
			if (context.Metadata.ModelType != typeof(string)) return null;
			// JSON 內容由另一套讀取，不經過這裡
			return context.BindingInfo.BindingSource?.CanAcceptDataFrom(BindingSource.Body) == true ? null : this;
		}

		public async Task BindModelAsync(ModelBindingContext bindingContext)
		{
			var loggers = (ILoggerFactory)bindingContext.HttpContext.RequestServices.GetService(typeof(ILoggerFactory))!;
			await new SimpleTypeModelBinder(typeof(string), loggers).BindModelAsync(bindingContext);
			if (bindingContext.Result.Model is string text && text.Contains('\r'))
				bindingContext.Result = ModelBindingResult.Success(text.Replace("\r\n", "\n"));
		}
	}
}
