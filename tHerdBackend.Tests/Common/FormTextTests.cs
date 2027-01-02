using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using tHerdBackend.Services.Common;

namespace tHerdBackend.Tests.Common
{
	/// <summary>表單送上來的文字</summary>
	public class FormTextTests
	{
		[Fact]
		public async Task 表單的換行算一個字()
		{
			var metadata = new EmptyModelMetadataProvider().GetMetadataForType(typeof(string));
			var context = DefaultModelBindingContext.CreateBindingContext(
				new ActionContext { HttpContext = new DefaultHttpContext { RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider() } },
				new FormValueProvider(BindingSource.Form, new FormCollection(new Dictionary<string, StringValues> { ["text"] = "一\r\n二" }), null),
				metadata, null, "text");

			await new LineBreakStringBinder().BindModelAsync(context);

			Assert.Equal("一\n二", context.Result.Model);
		}	}
}
