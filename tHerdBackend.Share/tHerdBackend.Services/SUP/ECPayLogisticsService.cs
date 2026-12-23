using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.Interfaces.SUP;

namespace tHerdBackend.Services.SUP
{
	/// <summary>綠界的超商電子地圖</summary>
	public class ECPayLogisticsService : IECPayLogisticsService
	{
		private const string StageMapUrl = "https://logistics-stage.ecpay.com.tw/Express/map";

		/// <summary>綠界規格允許的超商物流子類型</summary>
		public static readonly IReadOnlySet<string> AllowedSubTypes = new HashSet<string>(StringComparer.Ordinal)
		{
			"FAMI", "UNIMART", "UNIMARTFREEZE", "HILIFE",
			"FAMIC2C", "UNIMARTC2C", "HILIFEC2C", "OKMARTC2C"
		};

		private readonly ECPayLogisticsConfig _config;

		public ECPayLogisticsService(IOptions<ECPayLogisticsConfig> config) => _config = config.Value;

		public string CreateMapForm(string logisticsSubType, bool isCollection, string serverReplyUrl, int device = 0)
		{
			if (!AllowedSubTypes.Contains(logisticsSubType)) throw new ArgumentException("不支援的物流類型");
			if (!Uri.TryCreate(serverReplyUrl, UriKind.Absolute, out var reply) || (reply.Scheme != Uri.UriSchemeHttps && reply.Scheme != Uri.UriSchemeHttp))
				throw new ArgumentException("回傳網址設定錯誤");

			var fields = new Dictionary<string, string?>
			{
				["MerchantID"] = _config.MerchantID,
				["LogisticsType"] = "CVS",
				["LogisticsSubType"] = logisticsSubType,
				["IsCollection"] = isCollection ? "Y" : "N",
				["ServerReplyURL"] = serverReplyUrl,
				["Device"] = device.ToString()
			};

			var mapUrl = string.IsNullOrWhiteSpace(_config.MapUrl) ? StageMapUrl : _config.MapUrl;
			var html = new StringBuilder();
			html.AppendLine($"<form id='ecpayLogisticsForm' method='POST' action='{WebUtility.HtmlEncode(mapUrl)}'>");
			foreach (var (name, value) in fields)
				html.AppendLine($"<input type='hidden' name='{WebUtility.HtmlEncode(name)}' value='{WebUtility.HtmlEncode(value ?? "")}' />");
			html.AppendLine("<script>document.getElementById('ecpayLogisticsForm').submit();</script>");
			html.AppendLine("</form>");
			return html.ToString();
		}
	}
}
