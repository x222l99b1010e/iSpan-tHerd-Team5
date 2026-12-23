using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.CS
{
	/// <summary>後台 FAQ 與它的關鍵字。Errors 有內容時沒有存檔</summary>
	public interface IFaqAdminService
	{
		Task<List<FaqCategoryOptionDto>> GetCategoriesAsync(CancellationToken ct = default);
		Task<(int Total, int Filtered, List<FaqRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(FaqFilter filter, ListQuery list, CancellationToken ct = default);

		/// <summary>沒有 id 是新增；找不到回傳 null</summary>
		Task<FaqFormDto?> GetFormAsync(int? id, CancellationToken ct = default);

		Task<(string Message, List<FieldError> Errors)> SaveAsync(FaqEditDto form, CancellationToken ct = default);
		Task<string> SetActiveAsync(int id, bool isActive, CancellationToken ct = default);

		/// <summary>連同關鍵字一起刪除。有會員回饋或聊天紀錄的不刪，訊息會說明是哪幾筆</summary>
		Task<string> DeleteAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

		Task<(int Total, int Filtered, List<FaqKeywordRowDto> Rows)> GetKeywordsAsync(string? search, ListQuery list, CancellationToken ct = default);

		/// <summary>沒有 keyword 是新增；找不到回傳 null</summary>
		Task<FaqKeywordFormDto?> GetKeywordFormAsync(string? keyword, CancellationToken ct = default);

		Task<(string Message, List<FieldError> Errors)> SaveKeywordAsync(FaqKeywordEditDto form, CancellationToken ct = default);
		Task<string> DeleteKeywordsAsync(IReadOnlyCollection<string> keywords, CancellationToken ct = default);
	}

	/// <summary>後台 FAQ 分類。Errors 有內容時沒有存檔</summary>
	public interface IFaqCategoryAdminService
	{
		Task<(int Total, int Filtered, List<FaqCategoryRowDto> Rows)> GetListAsync(string? keyword, ListQuery list, CancellationToken ct = default);

		/// <summary>沒有 id 是新增；找不到回傳 null</summary>
		Task<FaqCategoryFormDto?> GetFormAsync(int? id, CancellationToken ct = default);

		Task<(string Message, List<FieldError> Errors)> SaveAsync(FaqCategoryEditDto form, CancellationToken ct = default);
		Task SetOrderAsync(int id, int orderSeq, CancellationToken ct = default);
		Task<string> SetActiveAsync(int id, bool isActive, CancellationToken ct = default);

		/// <summary>底下還有 FAQ、工單或子分類的不刪，訊息會說明原因</summary>
		Task<string> DeleteAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);
	}
}
