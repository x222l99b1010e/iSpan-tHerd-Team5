using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.ORD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.ORD
{
	public class OrderPaymentService : IOrderPaymentService
	{
		public const string ItemName = "tHerd商品";

		private const string Waiting = "pending";
		private const string Success = "success";
		private const string Failed = "failed";
		private const string Received = "1|OK";
		private const string PaidTradeStatus = "1";

		private readonly tHerdDBContext _db;
		private readonly IECPayService _ecpay;
		private readonly ILogger<OrderPaymentService> _logger;

		public OrderPaymentService(tHerdDBContext db, IECPayService ecpay, ILogger<OrderPaymentService> logger)
		{
			_db = db;
			_ecpay = ecpay;
			_logger = logger;
		}

		/// <summary>綠界只收整數，建立付款與核對通知都用這一支</summary>
		public static int AmountOf(OrdOrder order)
			=> (int)Math.Round(order.Subtotal - order.DiscountTotal + order.ShippingFee, 0, MidpointRounding.AwayFromZero);

		public async Task<string> CreateFormAsync(string orderNo, int userNumberId, CancellationToken ct = default)
		{
			var order = await _db.OrdOrders.AsNoTracking()
				.FirstOrDefaultAsync(o => o.OrderNo == orderNo && o.UserNumberId == userNumberId && o.IsVisibleToMember, ct)
				?? throw new UserFacingException("找不到這張訂單");
			if (!OrderStatusRules.CanPay(order.PaymentStatus, order.OrderStatusId))
				throw new UserFacingException(OrderState.Is(order.OrderStatusId, OrderStatuses.Cancelled) ? "這張訂單已經取消，不能付款" : "這張訂單不需要付款");

			// 每次付款的交易編號都不同，要記下來，漏接通知時才知道要查哪幾筆
			var tradeNo = OrderNumbers.RetryTradeNo(order.OrderNo);
			_db.OrdPayments.Add(new OrdPayment
			{
				OrderId = order.OrderId,
				PaymentConfigId = order.PaymentConfigId,
				MerchantTradeNo = tradeNo,
				Amount = AmountOf(order),
				Status = Waiting,
				CreatedDate = TaiwanTime.Now
			});
			await _db.SaveChangesAsync(ct);
			return _ecpay.CreatePaymentForm(tradeNo, AmountOf(order), ItemName);
		}

		#region 付款結果通知

		public async Task<string> HandleNotificationAsync(IReadOnlyDictionary<string, string> fields, CancellationToken ct = default)
		{
			if (!_ecpay.IsAuthentic(fields))
			{
				_logger.LogWarning("綠界付款通知的檢查碼不對，沒有處理");
				return "0|CheckMacError";
			}

			var notice = PaymentNotice.From(fields);
			_logger.LogInformation("收到綠界付款通知 {TradeNo}，結果 {RtnCode}，金額 {Amount}", notice.MerchantTradeNo, notice.RtnCode, notice.Amount);
			return await ApplyNoticeAsync(notice, ct);
		}

		private async Task<string> ApplyNoticeAsync(PaymentNotice notice, CancellationToken ct)
		{
			await SaveNoticeAsync(notice, ct);

			return await _db.InTransactionAsync(async () =>
			{
				var orderNo = OrderNumbers.OrderNoOf(notice.MerchantTradeNo);
				// 同一張訂單的通知排隊處理，也和後台改狀態、自動取消互相等待
				var order = await _db.OrdOrders.FromSql($"SELECT * FROM ORD_Order WITH (UPDLOCK) WHERE OrderNo = {orderNo}").FirstOrDefaultAsync(ct);
				if (order == null)
				{
					_logger.LogError("綠界付款通知找不到訂單 {TradeNo}", notice.MerchantTradeNo);
					return "0|OrderNotFound";
				}
				if (notice.IsSuccess && notice.Amount != AmountOf(order))
				{
					_logger.LogError("綠界付款通知的金額 {Amount} 和訂單 {OrderNo} 的 {Expected} 不同，沒有改成已付款", notice.Amount, order.OrderNo, AmountOf(order));
					return "0|AmtMismatch";
				}

				var payment = await _db.OrdPayments.FirstOrDefaultAsync(p => p.MerchantTradeNo == notice.MerchantTradeNo, ct);
				// 這筆款項已經處理過。綠界沒收到回應會重送，順序也不一定，之後到的都不再改狀態
				if (payment is { Status: Success, SimulatePaid: false }) return Received;

				if (payment == null)
				{
					payment = new OrdPayment { OrderId = order.OrderId, PaymentConfigId = order.PaymentConfigId, MerchantTradeNo = notice.MerchantTradeNo, CreatedDate = TaiwanTime.Now };
					_db.OrdPayments.Add(payment);
				}
				payment.Amount = notice.Amount;
				payment.Status = notice.IsSuccess ? Success : Failed;
				payment.TradeNo = notice.TradeNo;
				payment.TradeDate = notice.PaymentDate;
				payment.SimulatePaid = notice.IsSimulated;
				payment.RtnCode = notice.RtnCode;
				payment.RtnMsg = notice.RtnMsg;

				// 綠界後台的「模擬付款」沒有真的收到錢
				if (notice.IsSuccess && !notice.IsSimulated) await ApplyPaidAsync(order, notice, ct);
				await _db.SaveChangesAsync(ct);
				return Received;
			}, ct);
		}

		public async Task<MissedPayment> CheckMissedAsync(int orderId, CancellationToken ct = default)
		{
			if (!_ecpay.IsConfigured) return MissedPayment.None;

			var orderNo = await _db.OrdOrders.Where(o => o.OrderId == orderId).Select(o => o.OrderNo).FirstAsync(ct);
			var payments = await _db.OrdPayments.AsNoTracking().Where(p => p.OrderId == orderId && p.MerchantTradeNo != null).ToListAsync(ct);
			// 結帳時的那一次用訂單編號當交易編號。模擬付款沒有真的收到錢，不用查
			var tradeNos = payments.Select(p => p.MerchantTradeNo).Append(orderNo).Distinct()
				.Except(payments.Where(p => p.SimulatePaid).Select(p => p.MerchantTradeNo));

			var result = MissedPayment.None;
			foreach (var tradeNo in tradeNos)
			{
				if (await _ecpay.QueryAsync(tradeNo, ct) is not { } answer)
				{
					result = MissedPayment.Unknown;
					continue;
				}
				if (answer.GetValueOrDefault("TradeStatus") != PaidTradeStatus) continue;

				_logger.LogWarning("訂單 {OrderNo} 沒有收到綠界的付款通知，查詢後確認已經付款", orderNo);
				await ApplyNoticeAsync(PaymentNotice.FromPaidQuery(answer), ct);
				return MissedPayment.Found;
			}
			return result;
		}

		private async Task ApplyPaidAsync(OrdOrder order, PaymentNotice notice, CancellationToken ct)
		{
			if (OrderStatusRules.CanPay(order.PaymentStatus, order.OrderStatusId))
			{
				order.ChangePaymentStatus(PaymentStatuses.Paid, AuditInfoDto.SystemUserId, $"綠界付款成功，交易編號 {notice.TradeNo}");
				return;
			}

			var cancelled = OrderState.Is(order.OrderStatusId, OrderStatuses.Cancelled);
			if (!cancelled && await IsMarkedPaidByStaffAsync(order, notice, ct))
			{
				order.ChangePaymentStatus(PaymentStatuses.Paid, AuditInfoDto.SystemUserId,
					$"訂單之前由人工改成已付款，現在才收到綠界的付款通知，交易編號 {notice.TradeNo}。沒有其他線上付款，當成同一筆");
				return;
			}

			// 商品可能已經賣給別人，不恢復訂單，交給客服退款
			if (cancelled) order.ChangePaymentStatus(PaymentStatuses.Refunding, AuditInfoDto.SystemUserId, $"訂單取消後收到款項，綠界交易編號 {notice.TradeNo}");
			_logger.LogWarning("訂單 {OrderNo} 不需要付款卻收到款項 {TradeNo}，已開工單請客服退款", order.OrderNo, notice.MerchantTradeNo);
			await OpenRefundTicketAsync(order, notice, cancelled ? "已經取消" : "已經付過款", ct);
		}

		/// <summary>訂單是不是漏接通知時由人工改成已付款的，也就是在這一筆之前沒有真的從綠界收到錢</summary>
		private async Task<bool> IsMarkedPaidByStaffAsync(OrdOrder order, PaymentNotice notice, CancellationToken ct)
			=> OrderState.Is(order.PaymentStatus, PaymentStatuses.Paid)
				&& !await _db.OrdPayments.AnyAsync(p => p.OrderId == order.OrderId && p.MerchantTradeNo != notice.MerchantTradeNo
					&& p.Status == Success && !p.SimulatePaid, ct);

		private async Task OpenRefundTicketAsync(OrdOrder order, PaymentNotice notice, string reason, CancellationToken ct)
		{
			var now = TaiwanTime.Now;
			var ticket = new CsTicket
			{
				UserId = order.UserNumberId,
				Email = await _db.AspNetUsers.Where(u => u.UserNumberId == order.UserNumberId).Select(u => u.Email).FirstOrDefaultAsync(ct),
				CategoryId = await _db.CsFaqCategories.Where(c => c.IsActive && c.CategoryName.Contains("退款"))
					.OrderBy(c => c.CategoryId).Select(c => (int?)c.CategoryId).FirstOrDefaultAsync(ct),
				Subject = $"待退款：訂單 {order.OrderNo} {reason}，又收到一筆款項",
				Status = TicketCodes.StatusPending,
				Priority = TicketCodes.PriorityHigh,
				CreatedDate = now
			};
			ticket.CsTicketHistories.Add(new CsTicketHistory
			{
				Action = "建立",
				NewStatus = (byte)TicketCodes.StatusPending,
				Note = "系統收到付款通知後自動建立",
				ChangedBy = AuditInfoDto.SystemUserId,
				ChangedDate = now
			});
			// 客服訊息在前台是當 HTML 顯示的
			ticket.CsTicketMessages.Add(new CsTicketMessage
			{
				SenderType = TicketCodes.SenderStaff,
				MessageText = WebUtility.HtmlEncode($"您的訂單 {order.OrderNo} {reason}，之後又收到一筆 {((decimal)notice.Amount).ToMoney()} 的款項"
					+ $"（綠界交易編號 {notice.TradeNo}）。我們會為您辦理退款，不需要再操作，完成後會在這裡通知您。"),
				CreatedDate = now
			});
			_db.CsTickets.Add(ticket);
		}

		/// <summary>原樣留底供查帳。存不進去只寫紀錄檔，不能影響付款狀態的更新</summary>
		private async Task SaveNoticeAsync(PaymentNotice notice, CancellationToken ct)
		{
			try
			{
				var seen = await _db.OrdEcpayReturnNotifications.AnyAsync(n => n.MerchantTradeNo == notice.MerchantTradeNo && n.TradeNo == notice.TradeNo
					&& n.RtnCode == notice.RtnCode && n.TradeAmt == notice.Amount && n.SimulatePaid == notice.IsSimulated, ct);
				if (seen) return;
				_db.OrdEcpayReturnNotifications.Add(notice.ToEntity());
				await _db.SaveChangesAsync(ct);
			}
			catch (DbUpdateException ex)
			{
				_db.ChangeTracker.Clear();
				_logger.LogError(ex, "綠界付款通知 {TradeNo} 沒有留底，付款狀態照常處理", notice.MerchantTradeNo);
			}
		}

		#endregion
	}

	/// <summary>綠界付款結果通知裡用得到的欄位，長度照資料表截短</summary>
	internal sealed class PaymentNotice
	{
		private const int SuccessCode = 1;

		private readonly IReadOnlyDictionary<string, string> _fields;

		private PaymentNotice(IReadOnlyDictionary<string, string> fields) => _fields = fields;

		public static PaymentNotice From(IReadOnlyDictionary<string, string> fields) => new(fields);

		/// <summary>查詢的回應和通知的欄位相同，只差用 TradeStatus 表示結果</summary>
		public static PaymentNotice FromPaidQuery(IReadOnlyDictionary<string, string> fields)
			=> new(new Dictionary<string, string>(fields) { ["RtnCode"] = SuccessCode.ToString(CultureInfo.InvariantCulture), ["RtnMsg"] = "沒有收到通知，查詢後確認已付款" });

		public string MerchantTradeNo => Text("MerchantTradeNo", 20);
		public string TradeNo => Text("TradeNo", 20);
		public int RtnCode => Number("RtnCode");
		public string RtnMsg => Text("RtnMsg", 200);
		public int Amount => Number("TradeAmt");
		public DateTime? PaymentDate => Date("PaymentDate");
		public bool IsSuccess => RtnCode == SuccessCode;
		public bool IsSimulated => Text("SimulatePaid", 1) == "1";

		public OrdEcpayReturnNotification ToEntity() => new()
		{
			ReceivedDate = TaiwanTime.Now,
			MerchantId = Text("MerchantID", 10),
			PlatformId = Text("PlatformID", 10),
			StoreId = Text("StoreID", 20),
			MerchantTradeNo = MerchantTradeNo,
			TradeNo = TradeNo,
			RtnCode = RtnCode,
			RtnMsg = RtnMsg,
			TradeAmt = Amount,
			PaymentType = Text("PaymentType", 20),
			PaymentTypeChargeFee = decimal.TryParse(Text("PaymentTypeChargeFee", 20), NumberStyles.Number, CultureInfo.InvariantCulture, out var fee) ? fee : null,
			TradeDate = Date("TradeDate") ?? TaiwanTime.Now,
			PaymentDate = PaymentDate,
			SimulatePaid = IsSimulated,
			CustomField1 = Text("CustomField1", 50),
			CustomField2 = Text("CustomField2", 50),
			CustomField3 = Text("CustomField3", 50),
			CustomField4 = Text("CustomField4", 50),
			CheckMacValue = Text("CheckMacValue", 300),
			RawBody = Cut(string.Join("&", _fields.Where(f => f.Key != "CheckMacValue").Select(f => $"{f.Key}={f.Value}")), 1000),
			FailReason = IsSuccess ? null : RtnMsg
		};

		private string Text(string name, int max) => Cut(_fields.GetValueOrDefault(name) ?? "", max);

		private static string Cut(string text, int max) => text.Length > max ? text[..max] : text;

		private int Number(string name) => int.TryParse(_fields.GetValueOrDefault(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

		private DateTime? Date(string name)
			=> DateTime.TryParseExact(_fields.GetValueOrDefault(name), "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;
	}
}
