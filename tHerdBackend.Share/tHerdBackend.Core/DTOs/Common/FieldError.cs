namespace tHerdBackend.Core.DTOs.Common
{
	/// <summary>表單欄位的錯誤：Field 用表單欄位名稱（例如 Skus[0].Barcode），空字串代表整張表單</summary>
	public record FieldError(string Field, string Message);
}
