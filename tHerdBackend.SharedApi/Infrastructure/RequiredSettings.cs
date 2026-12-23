namespace tHerdBackend.SharedApi.Infrastructure
{
	/// <summary>啟動時一次列出還沒填的設定，免得等客人用到那個功能才出錯。每個設定的用途見 README</summary>
	public static class RequiredSettings
	{
		private static readonly string[] Always =
		[
			"ConnectionStrings:DefaultConnection",
			"Jwt:Issuer", "Jwt:Audience", "Jwt:SigningKey",
			"Authentication:Google:ClientId", "Authentication:Google:ClientSecret",
			"CloudinarySettings:CloudName", "CloudinarySettings:ApiKey", "CloudinarySettings:ApiSecret"
		];

		// 少了只有那個功能不能用：本機開發提醒就好，其他環境不啟動
		private static readonly string[] ForRelease =
		[
			"Recaptcha:Secret",
			"SmtpSettings:smtpMailAddress", "SmtpSettings:smtpMailPassword",
			"ECPay:Payment:MerchantID", "ECPay:Payment:HashKey", "ECPay:Payment:HashIV",
			"ECPay:Payment:PaymentUrl", "ECPay:Payment:ReturnUrl", "ECPay:Payment:OrderResultUrl",
			"LinePay:ChannelId", "LinePay:ChannelSecret", "LinePay:BaseUrl", "LinePay:ConfirmUrl", "LinePay:CancelUrl"
		];

		// 本機開發有預設值（http://localhost:5173）
		private static readonly string[] HasLocalDefault = ["Auth:FrontBaseUrl", "Cors:AllowedOrigins:0"];

		/// <summary>少了必要設定就丟例外；回傳本機開發時還沒填的設定</summary>
		public static string[] Check(IConfiguration config, IHostEnvironment env)
		{
			string[] Missing(string[] keys) => [.. keys.Where(key => string.IsNullOrWhiteSpace(config[key]))];

			var required = Missing(env.IsDevelopment() ? Always : [.. Always, .. ForRelease, .. HasLocalDefault]);
			if (required.Length > 0) throw new InvalidOperationException($"還沒填的設定：{string.Join("、", required)}");
			return Missing(ForRelease);
		}
	}
}
