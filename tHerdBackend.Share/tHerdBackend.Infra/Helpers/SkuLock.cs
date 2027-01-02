using System.Text.Json;

namespace tHerdBackend.Infra.Helpers
{
	/// <summary>
	/// 鎖住 SKU，同一個 SKU 的異動排隊執行，交易結束才放開。一律依編號由小到大鎖，
	/// 而且要在鎖商品之前：結帳、取消、退貨、入庫與商品存檔同時進行時才不會互等
	/// </summary>
	public static class SkuLock
	{
		public const string Parameter = "@skuIds";

		public const string Sql = $"""
			DECLARE @ids TABLE (Id int PRIMARY KEY);
			INSERT INTO @ids SELECT CAST(value AS int) FROM OPENJSON({Parameter});
			DECLARE @id int = (SELECT MIN(Id) FROM @ids), @locked int;
			WHILE @id IS NOT NULL
			BEGIN
				SELECT @locked = SkuId FROM PROD_ProductSku WITH (UPDLOCK, HOLDLOCK) WHERE SkuId = @id;
				SET @id = (SELECT MIN(Id) FROM @ids WHERE Id > @id);
			END
			""";

		/// <summary>參數的值：不重複的 SKU 編號</summary>
		public static string ValueOf(IEnumerable<int> skuIds) => JsonSerializer.Serialize(skuIds.Distinct());
	}
}
