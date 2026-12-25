using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.CNT
{
	/// <summary>後台文章的清單、基本資料與回收桶</summary>
	public interface IArticleAdminService
	{
		Task<List<ArticleTypeDto>> GetTypesAsync(CancellationToken ct = default);
		Task<List<ArticleTagOptionDto>> GetTagsAsync(CancellationToken ct = default);
		Task<(int Total, int Filtered, List<ArticleRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(ArticleFilter filter, ListQuery list, CancellationToken ct = default);

		/// <summary>沒有 id 是新增；找不到或在回收桶回傳 null</summary>
		Task<ArticleFormDto?> GetFormAsync(int? id, CancellationToken ct = default);

		/// <summary>找不到回傳 null；回收桶裡的也看得到</summary>
		Task<ArticlePreviewDto?> GetPreviewAsync(int id, CancellationToken ct = default);

		/// <summary>建立草稿。Errors 有內容時沒有建立</summary>
		Task<(int PageId, List<FieldError> Errors)> CreateAsync(ArticleEditDto form, CancellationToken ct = default);

		/// <summary>Errors 有內容時沒有存檔</summary>
		Task<(string Message, List<FieldError> Errors)> SaveAsync(ArticleEditDto form, CancellationToken ct = default);

		/// <summary>移到回收桶，還沒執行的排程一起取消</summary>
		Task<string> TrashAsync(int id, CancellationToken ct = default);

		/// <summary>從回收桶還原成草稿</summary>
		Task<string> RestoreAsync(int id, CancellationToken ct = default);

		/// <summary>永久刪除。要先在回收桶，而且沒有購買與分享紀錄</summary>
		Task<string> DestroyAsync(int id, CancellationToken ct = default);
	}

	/// <summary>文章的內容區塊。存檔、刪除、排序都馬上生效</summary>
	public interface IArticleBlockAdminService
	{
		Task<List<ArticleBlockDto>> GetListAsync(int pageId, CancellationToken ct = default);

		/// <summary>id 是 0 時用 pageId 與 blockType 開一張新增的表單；找不到回傳 null</summary>
		Task<ArticleBlockFormDto?> GetFormAsync(int id, int pageId, string? blockType, CancellationToken ct = default);

		Task<(string Message, List<FieldError> Errors)> SaveAsync(ArticleBlockEditDto form, CancellationToken ct = default);
		Task<string> DeleteAsync(int id, CancellationToken ct = default);

		/// <param name="ids">這篇文章全部的區塊，照新的順序</param>
		Task ReorderAsync(int pageId, IReadOnlyList<int> ids, CancellationToken ct = default);
	}

	/// <summary>文章的發布、下架排程</summary>
	public interface IArticleScheduleAdminService
	{
		Task<(int Total, int Filtered, List<ScheduleRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(ScheduleFilter filter, ListQuery list, CancellationToken ct = default);
		Task<List<ScheduleRowDto>> GetByArticleAsync(int pageId, CancellationToken ct = default);

		/// <summary>沒有 id 是新增，pageId 有值代表已經決定是哪一篇；找不到回傳 null</summary>
		Task<ScheduleFormDto?> GetFormAsync(int? id, int? pageId, CancellationToken ct = default);

		Task<(string Message, List<FieldError> Errors)> SaveAsync(ScheduleEditDto form, CancellationToken ct = default);
		Task<string> DeleteAsync(int id, CancellationToken ct = default);

		/// <summary>上次執行到一半被中斷的排程改回待執行，回傳筆數。背景服務啟動時呼叫一次</summary>
		Task<int> ResetInterruptedAsync(CancellationToken ct = default);

		/// <summary>執行時間已到的排程</summary>
		Task RunDueAsync(CancellationToken ct = default);
	}

	/// <summary>文章與商品共用的標籤</summary>
	public interface ITagAdminService
	{
		Task<(int Total, int Filtered, List<TagRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(TagFilter filter, ListQuery list, CancellationToken ct = default);

		/// <summary>沒有 id 是新增；找不到回傳 null</summary>
		Task<TagFormDto?> GetFormAsync(int? id, CancellationToken ct = default);

		Task<(string Message, List<FieldError> Errors)> SaveAsync(TagEditDto form, CancellationToken ct = default);
		Task<string> SetActiveAsync(int id, bool isActive, CancellationToken ct = default);

		/// <summary>還有文章或商品在用的不刪，訊息會說明原因</summary>
		Task<string> DeleteAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

		/// <summary>找不到標籤回傳 null</summary>
		Task<TagProductsPageDto?> GetProductsPageAsync(int id, CancellationToken ct = default);

		/// <summary>已經加入與還沒加入這個標籤的商品</summary>
		Task<(int Total, int Filtered, List<TagProductRowDto> Rows, Dictionary<string, int> Counts)> GetProductsAsync(TagProductFilter filter, ListQuery list, CancellationToken ct = default);

		/// <summary>原本就在標籤裡的商品會略過，訊息會說明</summary>
		Task<string> AddProductsAsync(int id, IReadOnlyCollection<int> productIds, CancellationToken ct = default);
		Task<string> RemoveProductsAsync(int id, IReadOnlyCollection<int> productIds, CancellationToken ct = default);
	}
}
