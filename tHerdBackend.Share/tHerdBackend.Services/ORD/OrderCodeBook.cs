using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.ORD
{
	/// <summary>訂單模組的代碼與中文（SYS_Code）。既有資料的大小寫不一致，比對一律不分大小寫</summary>
	public class OrderCodeBook
	{
		private readonly Dictionary<string, List<StatusOption>> _codes;

		private OrderCodeBook(Dictionary<string, List<StatusOption>> codes) => _codes = codes;

		public static async Task<OrderCodeBook> LoadAsync(tHerdDBContext db, CancellationToken ct)
		{
			var rows = await db.SysCodes.AsNoTracking()
				.Where(c => c.ModuleId == "ORD" && c.IsActive)
				.OrderBy(c => c.CodeNo)
				.Select(c => new { c.CodeId, c.CodeNo, c.CodeDesc })
				.ToListAsync(ct);
			return new OrderCodeBook(rows.GroupBy(c => c.CodeId)
				.ToDictionary(g => g.Key, g => g.Select(c => new StatusOption(c.CodeNo, c.CodeDesc)).ToList()));
		}

		public static string CodeIdOf(OrderStatusField field) => field switch
		{
			OrderStatusField.Payment => PaymentStatuses.CodeId,
			OrderStatusField.Shipping => ShippingStatuses.CodeId,
			_ => OrderStatuses.CodeId
		};

		/// <summary>照處理流程排好的選項</summary>
		public IReadOnlyList<StatusOption> Options(OrderStatusField field) => field switch
		{
			OrderStatusField.Payment => Options(PaymentStatuses.CodeId, PaymentStatuses.All),
			OrderStatusField.Shipping => Options(ShippingStatuses.CodeId, ShippingStatuses.All),
			_ => Options(OrderStatuses.CodeId, OrderStatuses.All)
		};

		/// <summary>代碼表的全部選項，照代碼排</summary>
		public IReadOnlyList<StatusOption> Options(string codeId) => _codes.GetValueOrDefault(codeId, new());

		// 不在流程裡的代碼排最後
		private List<StatusOption> Options(string codeId, string[] order)
			=> _codes.GetValueOrDefault(codeId, new())
				.OrderBy(o => Array.IndexOf(order, o.Value) is var i && i < 0 ? int.MaxValue : i)
				.ToList();

		public StatusOption? Find(string codeId, string? value)
			=> _codes.GetValueOrDefault(codeId, new()).Find(o => OrderState.Is(value, o.Value));

		/// <summary>代碼表沒有的值照原樣顯示，才看得出資料有問題</summary>
		public string Text(string codeId, string? value) => Find(codeId, value)?.Text ?? value ?? "";

		public string Text(OrderStatusField field, string? value) => Text(CodeIdOf(field), value);

		/// <summary>退換貨原因：代碼的中文加上會員寫的說明。代碼表沒有的代碼（前台送出的舊值）只顯示說明</summary>
		public string ReturnReasonText(string? code, string? note)
		{
			var parts = new[] { Find(ReturnCodes.ReasonCodeId, code)?.Text, note?.Trim() }.Where(part => !string.IsNullOrEmpty(part)).Distinct();
			return string.Join("：", parts) is { Length: > 0 } text ? text : "沒有填寫";
		}
	}
}
