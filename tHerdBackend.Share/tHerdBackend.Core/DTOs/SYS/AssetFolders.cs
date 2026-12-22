namespace tHerdBackend.Core.DTOs.SYS
{
	/// <summary>
	/// 各頁面選圖、上傳固定使用的資料夾（模組／程式代號）。改名、搬走或刪掉，那些頁面就找不到圖，所以圖片管理不開放更動。
	/// 新的頁面要用圖庫時，資料夾也加在這裡
	/// </summary>
	public static class AssetFolders
	{
		private static readonly string[] InUse =
		[
			"CNT/PageBlocks", "CS/Ticket", "MKT/Ad", "PROD/Products", "SUP/Accordion", "SUP/Article", "SUP/Banner", "SUP/Logo", "USER/Avatar"
		];

		/// <summary>前台用替代文字比對品牌名稱來找圖的資料夾</summary>
		private static readonly string[] BrandImages = ["SUP/Accordion", "SUP/Logo"];

		public static bool IsInUse(string path)
			=> InUse.Any(folder => folder.Equals(path, StringComparison.OrdinalIgnoreCase) || folder.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase));

		public static bool IsBrandImages(string path) => BrandImages.Contains(path, StringComparer.OrdinalIgnoreCase);
	}
}
