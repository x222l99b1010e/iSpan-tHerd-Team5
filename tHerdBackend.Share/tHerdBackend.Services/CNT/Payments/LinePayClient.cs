using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace tHerdBackend.Services.CNT.Payments
{
	/// <summary>設定檔的 LinePay 區段</summary>
	public class LinePayOptions
	{
		public string ChannelId { get; set; } = "";
		public string ChannelSecret { get; set; } = "";
		public string BaseUrl { get; set; } = "";

		/// <summary>付款完、取消時 LINE Pay 要導回來的網址（這個網站的 api/cnt/payments/linepay/confirm 與 cancel）</summary>
		public string ConfirmUrl { get; set; } = "";
		public string CancelUrl { get; set; } = "";
	}

	/// <summary>LINE Pay 沒有接受請求，或連不上、逾時、回應看不懂</summary>
	public class LinePayException(string message, Exception? inner = null) : Exception(message, inner);

	public record LinePayRequest(string TransactionId, string PaymentUrl);

	/// <summary>一筆交易在 LINE Pay 那邊的狀態</summary>
	public enum LinePayState
	{
		/// <summary>會員還沒有同意付款</summary>
		Waiting,
		/// <summary>會員同意了，等網站確認後才會扣款</summary>
		Approved,
		/// <summary>已經扣款</summary>
		Paid,
		/// <summary>會員取消或逾時</summary>
		Cancelled,
		Failed
	}

	/// <summary>LINE Pay Online API v3。每個方法都只有兩種結果：成功，或丟 <see cref="LinePayException"/></summary>
	public class LinePayClient
	{
		private const string Success = "0000";
		private const string AlreadyRefunded = "1165";

		// 官方文件要求確認付款至少等 40 秒，其他至少 20 秒
		private static readonly TimeSpan ConfirmTimeout = TimeSpan.FromSeconds(40);
		private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(20);

		private readonly HttpClient _http;
		private readonly LinePayOptions _options;

		public LinePayClient(HttpClient http, IOptions<LinePayOptions> options)
		{
			_http = http;
			_options = options.Value;
			if (IsConfigured) _http.BaseAddress = new Uri(_options.BaseUrl);
		}

		public bool IsConfigured => new[] { _options.BaseUrl, _options.ChannelId, _options.ChannelSecret, _options.ConfirmUrl, _options.CancelUrl }.All(value => !string.IsNullOrWhiteSpace(value));

		/// <summary>建立付款，回傳交易編號與要導去的付款網址</summary>
		public async Task<LinePayRequest> RequestAsync(int purchaseId, string title, decimal amount, CancellationToken ct = default)
		{
			var price = WholeAmount(amount);
			var name = title.Length > 100 ? title[..100] : title;
			var info = await SendAsync(HttpMethod.Post, "/v3/payments/request", new
			{
				amount = price,
				currency = "TWD",
				// 同一筆購買重新付款時，訂單編號也不能重複
				orderId = $"ARTICLE-{purchaseId}-{Guid.NewGuid():N}",
				packages = new[] { new { id = "1", amount = price, name, products = new[] { new { name, quantity = 1, price } } } },
				redirectUrls = new
				{
					confirmUrl = $"{_options.ConfirmUrl}?purchaseId={purchaseId}",
					cancelUrl = $"{_options.CancelUrl}?purchaseId={purchaseId}"
				}
			}, DefaultTimeout, ct);
			try
			{
				return new(info.GetProperty("transactionId").GetInt64().ToString(), info.GetProperty("paymentUrl").GetProperty("web").GetString()!);
			}
			catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException or FormatException)
			{
				throw new LinePayException("建立付款的回應沒有交易編號或付款網址", ex);
			}
		}

		/// <summary>會員同意後真正扣款，金額要和建立付款時一樣</summary>
		public Task ConfirmAsync(string transactionId, decimal amount, CancellationToken ct = default)
			=> SendAsync(HttpMethod.Post, $"/v3/payments/{Checked(transactionId)}/confirm", new { amount = WholeAmount(amount), currency = "TWD" }, ConfirmTimeout, ct);

		public async Task<LinePayState> CheckAsync(string transactionId, CancellationToken ct = default)
		{
			var (code, _) = await CallAsync(HttpMethod.Get, $"/v3/payments/requests/{Checked(transactionId)}/check", null, DefaultTimeout, ct);
			return code switch
			{
				"0000" => LinePayState.Waiting,
				"0110" => LinePayState.Approved,
				"0121" => LinePayState.Cancelled,
				"0122" => LinePayState.Failed,
				"0123" => LinePayState.Paid,
				_ => throw new LinePayException($"查詢付款狀態失敗，代碼 {code}")
			};
		}

		/// <summary>全額退款。已經退過也算成功</summary>
		public async Task RefundAsync(string transactionId, CancellationToken ct = default)
		{
			var (code, _) = await CallAsync(HttpMethod.Post, $"/v3/payments/{Checked(transactionId)}/refund", new { }, DefaultTimeout, ct);
			if (code is not (Success or AlreadyRefunded)) throw new LinePayException($"退款失敗，代碼 {code}");
		}

		private async Task<JsonElement> SendAsync(HttpMethod method, string path, object? body, TimeSpan timeout, CancellationToken ct)
		{
			var (code, info) = await CallAsync(method, path, body, timeout, ct);
			return code == Success ? info : throw new LinePayException($"LINE Pay 沒有接受請求，代碼 {code}");
		}

		private async Task<(string Code, JsonElement Info)> CallAsync(HttpMethod method, string path, object? body, TimeSpan timeout, CancellationToken ct)
		{
			if (!IsConfigured) throw new LinePayException("沒有設定 LinePay");

			var json = body == null ? "" : JsonSerializer.Serialize(body);
			var nonce = Guid.NewGuid().ToString("N");
			using var request = new HttpRequestMessage(method, path);
			request.Headers.Add("X-LINE-ChannelId", _options.ChannelId);
			request.Headers.Add("X-LINE-Authorization-Nonce", nonce);
			request.Headers.Add("X-LINE-Authorization", Sign(_options.ChannelSecret + path + json + nonce));
			if (body != null) request.Content = new StringContent(json, Encoding.UTF8, "application/json");

			using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
			limit.CancelAfter(timeout);
			try
			{
				using var response = await _http.SendAsync(request, limit.Token);
				response.EnsureSuccessStatusCode();
				var result = await response.Content.ReadFromJsonAsync<JsonElement>(limit.Token);
				return (result.GetProperty("returnCode").GetString() ?? "", result.TryGetProperty("info", out var info) ? info : default);
			}
			catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException
				|| (ex is OperationCanceledException && !ct.IsCancellationRequested))
			{
				throw new LinePayException("連不上 LINE Pay、逾時，或回應看不懂", ex);
			}
		}

		private string Sign(string message) => Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(_options.ChannelSecret), Encoding.UTF8.GetBytes(message)));

		// 交易編號會放進網址
		private static string Checked(string transactionId)
			=> transactionId is { Length: > 0 and <= 50 } && transactionId.All(char.IsAsciiDigit) ? transactionId : throw new LinePayException("交易編號格式不正確");

		// 新台幣沒有小數，有小數時不送出，避免扣到別的金額
		private static int WholeAmount(decimal amount)
			=> amount is > 0 and <= int.MaxValue && amount == decimal.Truncate(amount) ? (int)amount : throw new LinePayException("付款金額必須是大於 0 的整數");
	}
}
