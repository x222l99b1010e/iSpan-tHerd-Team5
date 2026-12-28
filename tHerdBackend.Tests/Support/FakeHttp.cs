using System.Net;

namespace tHerdBackend.Tests.Support
{
	/// <summary>代替外部網站回答，不會真的連出去。回傳 null 代表連不上</summary>
	public sealed class FakeHttp(Func<HttpRequestMessage, Task<string?>> answer) : HttpMessageHandler
	{
		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
			=> new(HttpStatusCode.OK) { Content = new StringContent(await answer(request) ?? throw new HttpRequestException("連不上")) };
	}
}
