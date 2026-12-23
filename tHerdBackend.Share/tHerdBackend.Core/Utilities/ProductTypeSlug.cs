namespace tHerdBackend.Core.Utilities
{
	/// <summary>商品分類在網址上的寫法：代碼加編號，例如 souk-1149。前台只認最後的編號</summary>
	public static class ProductTypeSlug
	{
		public static string Of(string? code, int productTypeId)
			=> $"{(code ?? "").Trim().ToLowerInvariant()}-{productTypeId}".TrimStart('-');
	}
}
