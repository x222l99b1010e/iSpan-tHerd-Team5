using System.Globalization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.ORD
{
	/// <summary>訂單編號，以及送給綠界的交易編號</summary>
	public static class OrderNumbers
	{
		// 綠界不收用過的交易編號，再次付款時在訂單編號後面加上這個字母與隨機數字
		public const string RetryMark = "R";

		/// <summary>日期加 7 位隨機數字，不能從一個編號猜出別人的</summary>
		public static async Task<string> NextAsync(tHerdDBContext db, CancellationToken ct)
		{
			var date = TaiwanTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
			while (true)
			{
				var number = date + Digits(7);
				if (!await db.OrdOrders.AnyAsync(o => o.OrderNo == number, ct)) return number;
			}
		}

		public static string RetryTradeNo(string orderNo) => orderNo + RetryMark + Digits(4);

		/// <summary>由綠界交易編號找回訂單編號</summary>
		public static string OrderNoOf(string tradeNo) => tradeNo.Split(RetryMark)[0];

		private static string Digits(int count)
			=> RandomNumberGenerator.GetInt32((int)Math.Pow(10, count)).ToString(CultureInfo.InvariantCulture).PadLeft(count, '0');
	}
}
