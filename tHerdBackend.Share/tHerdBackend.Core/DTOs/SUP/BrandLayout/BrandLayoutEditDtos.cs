using System.ComponentModel.DataAnnotations;
using tHerdBackend.Core.DTOs.Common;

namespace tHerdBackend.Core.DTOs.SUP.BrandLayout
{
	/// <summary>版面區塊的種類，值就是 LayoutJson 的 type（前台也用這幾個值）</summary>
	public static class BrandBlockTypes
	{
		public const string Banner = "Banner";
		public const string Accordion = "Accordion";
		public const string Article = "Article";

		public static string NameOf(string type) => type switch
		{
			Banner => "橫幅",
			Accordion => "重點說明",
			Article => "文章",
			_ => type
		};
	}

	/// <summary>一個品牌的所有版面版本</summary>
	public class BrandLayoutListDto
	{
		public int BrandId { get; set; }
		public string BrandName { get; set; } = string.Empty;

		/// <summary>還沒有啟用任何版本時，前台直接顯示這幾段舊的重點說明</summary>
		public int LegacyCount { get; set; }
		public string? BannerUrl { get; set; }
		public List<BrandLayoutRowDto> Layouts { get; set; } = new();
	}

	public class BrandLayoutRowDto
	{
		public int LayoutId { get; set; }
		public string? LayoutVersion { get; set; }
		public bool IsActive { get; set; }
		public AuditInfoDto Audit { get; set; } = new();
	}

	/// <summary>新版本的內容從哪裡來</summary>
	public enum BrandLayoutSource
	{
		/// <summary>空白</summary>
		Blank,

		/// <summary>品牌頁現在顯示的橫幅與重點說明（還沒有版面版本的品牌）</summary>
		Current,

		/// <summary>複製另一個版本</summary>
		Copy
	}

	/// <summary>版面編輯頁：一個版本與它的所有區塊</summary>
	public class BrandLayoutEditDto
	{
		public int BrandId { get; set; }

		/// <summary>0 是新增</summary>
		public int LayoutId { get; set; }

		/// <summary>打開時資料的最後異動時間，存檔時用來檢查有沒有被別人改過</summary>
		public long Version { get; set; }

		[Display(Name = "版本名稱")]
		[Required(ErrorMessage = "請填版本名稱")]
		[StringLength(50, ErrorMessage = "版本名稱最多 50 字")]
		public string LayoutVersion { get; set; } = string.Empty;

		public List<BrandLayoutBlockDto> Blocks { get; set; } = new();

		// 以下只給畫面顯示，存檔時不採用
		public string? BrandName { get; set; }
		public bool IsActive { get; set; }
	}

	public class BrandLayoutBlockDto
	{
		public string Type { get; set; } = string.Empty;

		/// <summary>重點說明、文章在各自資料表的編號；0 是新區塊。橫幅不用</summary>
		public int ContentId { get; set; }

		public string? Title { get; set; }
		public string? Content { get; set; }

		/// <summary>關閉的區塊保留在後台，前台不顯示</summary>
		public bool IsActive { get; set; } = true;

		public int? FileId { get; set; }
		public string? FileUrl { get; set; }

		/// <summary>橫幅圖片停用或刪除，前台不顯示；只用來在編輯頁提醒</summary>
		public bool IsHidden { get; set; }

		public string? LinkUrl { get; set; }
	}
}
