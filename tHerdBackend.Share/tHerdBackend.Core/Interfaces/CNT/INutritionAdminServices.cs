using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.CNT
{
	/// <summary>後台的食材與它的營養數值</summary>
	public interface IFoodAdminService
	{
		Task<List<NutritionOptionDto>> GetCategoriesAsync(CancellationToken ct = default);
		Task<List<NutritionOptionDto>> GetDataTypesAsync(CancellationToken ct = default);
		Task<(int Total, int Filtered, List<FoodRowDto> Rows)> GetListAsync(FoodFilter filter, ListQuery list, CancellationToken ct = default);

		/// <summary>沒有 id 是新增；找不到回傳 null</summary>
		Task<FoodFormDto?> GetFormAsync(int? id, CancellationToken ct = default);

		Task<FoodDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default);
		Task<FoodValuesDto?> GetValuesAsync(int id, CancellationToken ct = default);

		/// <summary>只存基本資料。Errors 有內容時沒有存檔；Version 是存檔後的新版本</summary>
		Task<(int SampleId, string? Version, List<FieldError> Errors)> SaveAsync(FoodEditDto form, CancellationToken ct = default);

		/// <summary>
		/// 一次存多筆改過的數值，任何一筆不合格就整批不存。Changed 是真的有變動的筆數。
		/// Warnings 有內容時整批沒有存，管理者看過提醒後用 confirmed 再存一次
		/// </summary>
		Task<(int Changed, List<string> Warnings)> SaveValuesAsync(int id, IReadOnlyCollection<FoodValueEditDto> values, bool confirmed, CancellationToken ct = default);

		/// <summary>回傳提醒；有內容時沒有加入，管理者看過後用 confirmed 再加一次</summary>
		Task<List<string>> AddValueAsync(int id, FoodValueEditDto value, bool confirmed, CancellationToken ct = default);
		Task DeleteValueAsync(int id, long measurementId, CancellationToken ct = default);

		/// <summary>連同它的營養數值一起刪除</summary>
		Task<string> DeleteAsync(int id, CancellationToken ct = default);
	}

	/// <summary>後台的營養素，以及食品、營養素兩種分類</summary>
	public interface IAnalyteAdminService
	{
		Task<List<NutritionOptionDto>> GetCategoryOptionsAsync(CancellationToken ct = default);
		Task<(int Total, int Filtered, List<AnalyteRowDto> Rows)> GetListAsync(AnalyteFilter filter, ListQuery list, CancellationToken ct = default);

		/// <summary>沒有 id 是新增；找不到回傳 null</summary>
		Task<AnalyteFormDto?> GetFormAsync(int? id, CancellationToken ct = default);

		Task<(string Message, List<FieldError> Errors)> SaveAsync(AnalyteEditDto form, CancellationToken ct = default);

		/// <summary>還有食材在用的不刪，訊息會說明原因</summary>
		Task<string> DeleteAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

		/// <param name="type">NutritionCategoryEditDto 的 Food 或 Analyte</param>
		Task<List<NutritionCategoryRowDto>> GetCategoriesAsync(string type, CancellationToken ct = default);

		Task<(string Message, List<FieldError> Errors)> SaveCategoryAsync(NutritionCategoryEditDto form, CancellationToken ct = default);
		Task<string> DeleteCategoryAsync(string type, int id, CancellationToken ct = default);
	}
}
