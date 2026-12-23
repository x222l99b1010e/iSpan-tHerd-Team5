namespace tHerdBackend.Core.Utilities
{
	/// <summary>金額顯示：NT$1,234，有小數才顯示小數。前端用 tHerd.money</summary>
	public static class Money
	{
		public static string ToMoney(this decimal amount) => (amount < 0 ? "-NT$" : "NT$") + Math.Abs(amount).ToString("#,##0.##");
	}
}
