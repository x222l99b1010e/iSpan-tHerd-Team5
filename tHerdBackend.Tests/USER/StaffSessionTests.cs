using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using System.Security.Claims;
using tHerdBackend.USER.Rcl.Services;

namespace tHerdBackend.Tests.USER
{
	/// <summary>後台登入多久沒使用要重新登入，用可以往後調的時鐘測</summary>
	public class StaffSessionTests
	{
		private const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;

		private readonly Clock _clock = new();
		private readonly ServiceProvider _services;
		private string _cookie = "";

		public StaffSessionTests()
		{
			var services = new ServiceCollection();
			services.AddLogging();
			services.AddDataProtection().UseEphemeralDataProtectionProvider();
			services.AddSingleton<TimeProvider>(_clock);
			services.AddAuthentication(Scheme).AddCookie(StaffSession.Apply);
			_services = services.BuildServiceProvider();
		}

		// 每隔 hours 小時使用一次，看第 times 次還有沒有登入
		[Theory]
		[InlineData(false, 7.9, 1, true)]
		[InlineData(false, 8.1, 1, false)]
		[InlineData(false, 7, 5, true)]
		[InlineData(true, 13 * 24, 1, true)]
		[InlineData(true, 15 * 24, 1, false)]
		[InlineData(true, 13 * 24, 5, true)]
		public async Task 沒使用超過時間才要重新登入(bool remember, double hours, int times, bool signedIn)
		{
			await SignInAsync(remember);

			var result = true;
			for (var i = 0; i < times && result; i++)
			{
				_clock.Now += TimeSpan.FromHours(hours);
				result = await VisitAsync();
			}

			Assert.Equal(signedIn, result);
		}

		[Fact]
		public async Task 勾記住我關掉瀏覽器後還在()
		{
			Assert.Null((await SignInAsync(remember: false)).Expires);
			Assert.Equal(_clock.Now + StaffSession.Remembered, (await SignInAsync(remember: true)).Expires);
		}

		private async Task<SetCookieHeaderValue> SignInAsync(bool remember)
		{
			var context = NewRequest();
			var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "員工")], Scheme));
			await context.SignInAsync(Scheme, user, new AuthenticationProperties { IsPersistent = remember });
			return Keep(context)!;
		}

		/// <summary>打開一頁，回傳還有沒有登入</summary>
		private async Task<bool> VisitAsync()
		{
			var context = NewRequest();
			var result = await context.AuthenticateAsync(Scheme);
			await context.Features.GetRequiredFeature<Response>().StartAsync();
			Keep(context);
			return result.Succeeded;
		}

		private DefaultHttpContext NewRequest()
		{
			var response = new Response();
			var context = new DefaultHttpContext { RequestServices = _services.CreateScope().ServiceProvider };
			context.Features.Set<IHttpResponseFeature>(response);
			context.Features.Set(response);
			context.Request.Headers.Cookie = _cookie;
			return context;
		}

		/// <summary>跟瀏覽器一樣，收到新的 cookie 就換掉舊的</summary>
		private SetCookieHeaderValue? Keep(HttpContext context)
		{
			var cookie = context.Response.GetTypedHeaders().SetCookie.SingleOrDefault();
			if (cookie != null) _cookie = $"{cookie.Name}={cookie.Value}";
			return cookie;
		}

		/// <summary>延長登入是在回應送出前才寫 cookie，預設的回應物件不會執行這一步</summary>
		private sealed class Response : HttpResponseFeature
		{
			private readonly List<Func<Task>> _starting = [];

			public override void OnStarting(Func<object, Task> callback, object state) => _starting.Add(() => callback(state));

			public async Task StartAsync()
			{
				foreach (var write in _starting) await write();
			}
		}

		private sealed class Clock : TimeProvider
		{
			public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

			public override DateTimeOffset GetUtcNow() => Now;
		}
	}
}
