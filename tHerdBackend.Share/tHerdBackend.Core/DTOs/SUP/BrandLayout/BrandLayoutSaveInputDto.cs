using System.ComponentModel.DataAnnotations;

namespace tHerdBackend.Core.DTOs.SUP.BrandLayout
{
	/// <summary>
	/// 專門用於接收表單數據
	/// </summary>
	public class BrandLayoutSaveInputDto
	{
		public int BrandId { get; set; } // 從隱藏欄位取得
		public int? LayoutId { get; set; } // 這個是版面 ID（編輯時有值）
		public string? LayoutVersion { get; set; }

		// 前端傳來的完整版面內容
		[Required(ErrorMessage = "版面配置內容不能為空。")]
		public List<BaseLayoutBlockDto> FullLayoutJson { get; set; } = new List<BaseLayoutBlockDto>();
	}
}
