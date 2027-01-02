using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Web_Datatables;

namespace tHerdBackend.Core.Interfaces.USER
{
	/// <summary>後台員工管理。不能做的事（找不到人、最後一位超級管理員等）一律丟 UserFacingException</summary>
	public interface IStaffAdminService
	{
		/// <summary>可以指定給員工的角色；沒有模組的角色登入後什麼都不能用，名稱後面會註明</summary>
		Task<List<RoleOptionDto>> GetRolesAsync(CancellationToken ct = default);

		Task<(int Total, int Filtered, List<AccountRowDto> Rows)> GetListAsync(StaffFilterDto filter, ListQuery list, CancellationToken ct = default);

		/// <summary>id 沒給是新增用的空白表單；找不到員工回 null</summary>
		Task<StaffEditDto?> GetFormAsync(string? id, CancellationToken ct = default);

		/// <summary>新增員工，回傳初始密碼（只有這一次看得到）</summary>
		Task<string> CreateAsync(StaffEditDto form, CancellationToken ct = default);

		Task UpdateAsync(StaffEditDto form, CancellationToken ct = default);
		Task UpdateFieldAsync(string? id, string? field, string? value, CancellationToken ct = default);
		Task SetActiveAsync(string? id, bool isActive, CancellationToken ct = default);
		Task ChangeRoleAsync(string? id, string? roleId, CancellationToken ct = default);
		Task ChangePasswordAsync(string? id, string password, CancellationToken ct = default);

		/// <summary>手機遺失又沒有復原碼的員工登不進來時，關掉兩步驟驗證，登入後再自己重新設定</summary>
		Task ResetTwoFactorAsync(string? id, CancellationToken ct = default);
	}

	/// <summary>後台會員管理：只處理「只有 Member 角色」的帳號</summary>
	public interface IMemberAdminService
	{
		Task<(int Total, int Filtered, List<AccountRowDto> Rows)> GetListAsync(ListQuery list, CancellationToken ct = default);

		/// <summary>id 沒給是新增用的空白表單；找不到會員回 null</summary>
		Task<MemberEditDto?> GetFormAsync(string? id, CancellationToken ct = default);

		/// <summary>新增會員，回傳初始密碼（只有這一次看得到）</summary>
		Task<string> CreateAsync(MemberEditDto form, CancellationToken ct = default);

		Task UpdateAsync(MemberEditDto form, CancellationToken ct = default);
		Task UpdateFieldAsync(string? id, string? field, string? value, CancellationToken ct = default);
		Task SetActiveAsync(string? id, bool isActive, CancellationToken ct = default);

		/// <summary>換成隨機密碼並登出所有裝置，回傳新密碼（只有這一次看得到）</summary>
		Task<string> ResetPasswordAsync(string? id, CancellationToken ct = default);

		/// <summary>手機和復原碼都遺失的會員登不進來時，關掉兩步驟驗證並登出所有裝置，留下紀錄並寄信通知會員</summary>
		Task CloseTwoFactorAsync(string? id, string? reason, CancellationToken ct = default);
	}

	/// <summary>角色與模組權限</summary>
	public interface IRoleAdminService
	{
		Task<(int Total, int Filtered, List<RoleRowDto> Rows)> GetListAsync(ListQuery list, CancellationToken ct = default);
		Task<RoleEditDto?> GetFormAsync(string? id, CancellationToken ct = default);
		Task CreateAsync(RoleEditDto form);

		/// <summary>建立後只能改描述，名稱不能改</summary>
		Task UpdateDescriptionAsync(RoleEditDto form);
		Task DeleteAsync(string? id, CancellationToken ct = default);
		Task<RoleModulesDto?> GetModulesAsync(string? id, CancellationToken ct = default);
		Task SaveModulesAsync(RoleModulesDto form, CancellationToken ct = default);
	}

	/// <summary>員工自己的個人資料：只動登入中的這個帳號</summary>
	public interface IMyAccountService
	{
		Task<MyProfileDto?> GetProfileAsync(CancellationToken ct = default);
		/// <summary>回傳存檔後的版本，同一頁再改時要用</summary>
		Task<string> UpdateProfileAsync(MyProfileDto form);
		Task ChangePasswordAsync(MyPasswordDto form);

		/// <summary>現在的密碼是不是管理員給的</summary>
		Task<bool> HasHandedPasswordAsync();

		/// <summary>把管理員給的密碼換成自己的；已經換過時不做任何事，回傳 false</summary>
		Task<bool> ReplaceHandedPasswordAsync(string newPassword);
	}
}
