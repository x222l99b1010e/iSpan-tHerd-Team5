using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.MKT
{
	/// <summary>後台的活動、優惠券、廣告都有的清單與月曆</summary>
	public interface IMktListService<TRow> where TRow : MktRowDto
	{
		/// <summary>Counts 是每個狀態分頁的筆數，跟著關鍵字一起變</summary>
		Task<(int Total, int Filtered, List<TRow> Rows, Dictionary<string, int> Counts)> GetListAsync(MktFilter filter, ListQuery list, CancellationToken ct = default);

		/// <summary>跟這段日期有重疊的資料（to 不含當天）</summary>
		Task<List<MktEventDto>> GetEventsAsync(DateTime from, DateTime to, CancellationToken ct = default);
	}

	/// <summary>活動管理</summary>
	public interface ICampaignAdminService : IMktListService<CampaignRowDto>
	{
		Task<CampaignFormDto?> GetFormAsync(int? id, CancellationToken ct = default);

		/// <summary>Errors 是欄位錯誤，有錯誤時不會存檔</summary>
		Task<(string Message, List<FieldError> Errors)> SaveAsync(CampaignEditDto form, int userId, CancellationToken ct = default);

		Task DeleteAsync(int id, CancellationToken ct = default);
	}

	/// <summary>優惠券與使用門檻管理</summary>
	public interface ICouponAdminService : IMktListService<CouponRowDto>
	{
		Task<CouponFormDto?> GetFormAsync(int? id, CancellationToken ct = default);
		Task<(string Message, List<FieldError> Errors)> SaveAsync(CouponEditDto form, int userId, CancellationToken ct = default);
		Task DeleteAsync(int id, CancellationToken ct = default);

		Task<List<CouponRuleRowDto>> GetRulesAsync(CancellationToken ct = default);
		Task<CouponRuleEditDto?> GetRuleFormAsync(int? id, CancellationToken ct = default);
		Task SaveRuleAsync(CouponRuleEditDto form, int userId, CancellationToken ct = default);
	}

	/// <summary>廣告管理</summary>
	public interface IAdAdminService : IMktListService<AdRowDto>
	{
		Task<AdFormDto?> GetFormAsync(int? id, CancellationToken ct = default);
		Task<(string Message, List<FieldError> Errors)> SaveAsync(AdEditDto form, int userId, CancellationToken ct = default);
		Task DeleteAsync(int id, CancellationToken ct = default);
	}
}
