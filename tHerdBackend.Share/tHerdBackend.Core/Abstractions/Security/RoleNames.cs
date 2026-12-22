namespace tHerdBackend.Core.Abstractions.Security
{
	/// <summary>
	/// 程式會用到的角色名稱。前後台共用帳號：會員是 Member，其他角色都是員工
	/// </summary>
	public static class RoleNames
	{
		public const string SuperAdmin = "超級管理員";
		public const string Member = "Member";

		/// <summary>至少有一個會員以外的角色</summary>
		public static bool IsStaff(IEnumerable<string?> roles) => roles.Any(r => !string.IsNullOrEmpty(r) && r != Member);
	}
}
