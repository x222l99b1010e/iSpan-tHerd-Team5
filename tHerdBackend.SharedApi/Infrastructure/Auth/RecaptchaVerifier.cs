namespace tHerdBackend.SharedApi.Infrastructure.Auth
{
	/// <summary>登入頁的「我不是機器人」，向 Google 確認</summary>
	public class RecaptchaVerifier
	{
		private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

		private readonly IHttpClientFactory _http;
		private readonly IConfiguration _config;

		public RecaptchaVerifier(IHttpClientFactory http, IConfiguration config)
		{
			_http = http;
			_config = config;
		}

		private sealed record Reply(bool Success);

		/// <summary>沒通過回 false；Google 沒有回應時丟例外</summary>
		public virtual async Task<bool> IsHumanAsync(string? token, CancellationToken ct = default)
		{
			if (string.IsNullOrWhiteSpace(token)) return false;

			using var client = _http.CreateClient();
			client.Timeout = Timeout;
			using var form = new FormUrlEncodedContent(new Dictionary<string, string>
			{
				["secret"] = _config["Recaptcha:Secret"] ?? "",
				["response"] = token
			});
			using var response = await client.PostAsync("https://www.google.com/recaptcha/api/siteverify", form, ct);
			response.EnsureSuccessStatusCode();
			return (await response.Content.ReadFromJsonAsync<Reply>(ct))?.Success == true;
		}
	}
}
