namespace tHerdBackend.Core.Interfaces.ORD
{
	/// <summary>綠界信用卡付款的表單與驗簽</summary>
	public interface IECPayService
	{
		/// <summary>產生自動送出到綠界的付款表單。tradeNo 每次付款都要不同，最多 20 個英數字</summary>
		string CreatePaymentForm(string tradeNo, int totalAmount, string itemName);

		/// <summary>通知的檢查碼對不對，不對代表不是綠界送的或內容被改過</summary>
		bool IsAuthentic(IReadOnlyDictionary<string, string> fields);
	}
}
