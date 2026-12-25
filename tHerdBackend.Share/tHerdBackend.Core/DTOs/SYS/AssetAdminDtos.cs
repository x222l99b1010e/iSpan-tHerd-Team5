using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.SYS
{
	/// <summary>圖片管理清單的查詢條件</summary>
	public class AssetFilter
	{
		public const string All = "all";
		public const string Active = "active";
		public const string Inactive = "inactive";
		public const string Trash = "trash";

		/// <summary>「全部」不含回收桶</summary>
		public static readonly IReadOnlyList<(string Value, string Text)> Tabs =
			[(All, "全部"), (Active, "啟用"), (Inactive, "停用"), (Trash, "回收桶")];

		public string? Tab { get; set; }
		public string? Keyword { get; set; }

		/// <summary>只看這個資料夾（含底下各層）；空白是全部檔案</summary>
		public int? FolderId { get; set; }
	}

	public class AssetRowDto
	{
		public int FileId { get; set; }
		public string Name { get; set; } = string.Empty;
		public string FileUrl { get; set; } = string.Empty;
		public string? MimeType { get; set; }
		public string? Caption { get; set; }
		public string Size { get; set; } = string.Empty;

		/// <summary>所在的資料夾；空白是資料夾已經不在了</summary>
		public string Folder { get; set; } = string.Empty;
		public DateTime CreatedDate { get; set; }
		public DateTime? RevisedDate { get; set; }
		public bool IsActive { get; set; }
		public bool IsDeleted { get; set; }

		/// <summary>正在使用這個檔案的地方，例如「商品 2」</summary>
		public List<string> Usages { get; set; } = new();
	}

	/// <summary>選擇圖片視窗的查詢條件</summary>
	public class AssetPickQuery
	{
		public const int PageSize = 30;

		public string? ModuleId { get; set; }
		public string? ProgId { get; set; }
		public string? Keyword { get; set; }
		public int Page { get; set; } = 1;
	}

	public class AssetEditDto
	{
		public const string IsActiveHelp = "停用後不能再被選用，前台的商品、評價、廣告、文章與品牌頁也不再顯示。客服附件、退貨照片與會員大頭貼不受影響。";

		public int FileId { get; set; }
		public string? Version { get; set; }

		[Display(Name = "替代文字")]
		[StringLength(AssetUploadRules.MaxAltTextLength, ErrorMessage = "替代文字最多 {1} 字")]
		public string? AltText { get; set; }

		[Display(Name = "說明")]
		[StringLength(AssetUploadRules.MaxCaptionLength, ErrorMessage = "說明最多 {1} 字")]
		public string? Caption { get; set; }

		[Display(Name = "啟用")]
		public bool IsActive { get; set; }
	}

	public class AssetFormDto : AssetEditDto
	{
		public string FileUrl { get; set; } = string.Empty;
		public string? FileKey { get; set; }
		public string? MimeType { get; set; }
		public int? Width { get; set; }
		public int? Height { get; set; }
		public string Size { get; set; } = string.Empty;
		public bool IsExternal { get; set; }
		public string Folder { get; set; } = string.Empty;
		public DateTime CreatedDate { get; set; }
		public DateTime? RevisedDate { get; set; }
		public List<string> Usages { get; set; } = new();
	}

	/// <summary>資料夾樹的一個節點，依畫面顯示的順序排好</summary>
	public class AssetFolderDto
	{
		public int FolderId { get; set; }
		public int? ParentId { get; set; }
		public string FolderName { get; set; } = string.Empty;
		public string Path { get; set; } = string.Empty;
		public int Depth { get; set; }

		/// <summary>檔案數，含底下各層</summary>
		public int Files { get; set; }

		/// <summary>各頁面選圖固定使用，不能改名、搬移、刪除</summary>
		public bool IsLocked { get; set; }

		/// <summary>可以直接上傳到這裡時的模組、程式代號</summary>
		public string? ModuleId { get; set; }
		public string? ProgId { get; set; }
	}

	public class FolderEditDto
	{
		/// <summary>0 是新增</summary>
		public int FolderId { get; set; }

		[Display(Name = "資料夾名稱")]
		[Required(ErrorMessage = "請填資料夾名稱")]
		[StringLength(100, ErrorMessage = "資料夾名稱最多 {1} 字")]
		[RegularExpression(@"[^/\\]+", ErrorMessage = "資料夾名稱不能有 / 或 \\")]
		public string FolderName { get; set; } = string.Empty;

		[Display(Name = "放在哪裡")]
		public int? ParentId { get; set; }
	}

	public class FolderFormDto : FolderEditDto
	{
		public List<AssetFolderDto> Parents { get; set; } = new();
	}
}
