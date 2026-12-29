namespace tHerdBackend.Core.Exceptions
{
	/// <summary>庫存不夠。訊息是寫給後台看的，前台結帳用 SkuId 換成客人看得懂的說明</summary>
	public class StockShortageException(int skuId, string message) : UserFacingException(message)
	{
		public int SkuId { get; } = skuId;
	}
}
