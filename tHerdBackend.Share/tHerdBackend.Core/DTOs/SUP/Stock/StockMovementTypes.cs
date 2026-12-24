namespace tHerdBackend.Core.DTOs.SUP.Stock
{
	/// <summary>庫存異動類型，存在 SUP_StockHistory.ChangeType</summary>
	public static class StockMovementTypes
	{
		public const string Purchase = "Purchase";
		public const string Adjust = "Adjust";
		public const string Sale = "Sale";
		public const string Reship = "Reship";
		public const string Return = "Return";
		public const string Expire = "Expire";

		public static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<string, string>
		{
			[Purchase] = "採購入庫",
			[Adjust] = "手動調整",
			[Sale] = "銷售出庫",
			[Reship] = "補寄出庫",
			[Return] = "退貨入庫",
			[Expire] = "到期報廢"
		};

		public static string Text(string? type)
			=> type != null && Names.TryGetValue(type, out var name) ? name : type ?? "－";
	}
}
