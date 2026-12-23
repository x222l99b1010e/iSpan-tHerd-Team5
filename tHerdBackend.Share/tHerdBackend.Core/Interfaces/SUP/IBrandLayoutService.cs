using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.DTOs.SUP.BrandLayout;

namespace tHerdBackend.Core.Interfaces.SUP
{
	/// <summary>
	/// 品牌頁版面。一個品牌可以有多個版本，同時只有一個啟用；
	/// 每個版本的重點說明與文章各自獨立，改草稿不會動到前台正在用的版本。
	/// </summary>
	public interface IBrandLayoutService
	{
		/// <summary>前台用：啟用中的版面，不含關閉的區塊；沒有啟用任何版本時改回舊的重點說明</summary>
		Task<BrandPageLayoutDto> GetPublishedAsync(int brandId, CancellationToken ct = default);

		Task<BrandLayoutListDto?> GetListAsync(int brandId, CancellationToken ct = default);

		/// <summary>打開既有版本；不是這個品牌的版本時為 null</summary>
		Task<BrandLayoutEditDto?> GetForEditAsync(int brandId, int layoutId, CancellationToken ct = default);

		/// <summary>準備一個新版本的內容，還沒有存檔</summary>
		Task<BrandLayoutEditDto?> PrepareNewAsync(int brandId, BrandLayoutSource source, int? copyFrom, CancellationToken ct = default);

		/// <summary>存檔。欄位有問題時回傳錯誤並且什麼都不存；成功時回傳版面編號</summary>
		Task<(int LayoutId, List<FieldError> Errors)> SaveAsync(BrandLayoutEditDto form, int userId, CancellationToken ct = default);

		/// <summary>改成前台使用的版本，品牌頁的橫幅跟著換</summary>
		Task ActivateAsync(int brandId, int layoutId, int userId, CancellationToken ct = default);

		Task DeactivateAsync(int brandId, int layoutId, int userId, CancellationToken ct = default);

		/// <summary>刪除沒有在使用的版本，連同它的重點說明與文章</summary>
		Task DeleteAsync(int brandId, int layoutId, CancellationToken ct = default);
	}
}
