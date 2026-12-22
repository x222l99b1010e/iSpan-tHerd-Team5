namespace tHerdBackend.Core.DTOs.Common
{
	/// <summary>建檔與最後異動的人員、時間（畫面用 _AuditInfo 顯示）</summary>
	public class AuditInfoDto
	{
		/// <summary>不是人做的異動（背景服務）寫這個編號</summary>
		public const int SystemUserId = 0;

		public int? CreatorId { get; set; }
		public string? CreatorName { get; set; }
		public DateTime CreatedDate { get; set; }
		public int? ReviserId { get; set; }
		public string? ReviserName { get; set; }
		public DateTime? RevisedDate { get; set; }

		public string Creator => Person(CreatorId, CreatorName);

		/// <summary>早期資料沒有寫建檔時間，存的是 0001/01/01</summary>
		public string Created => CreatedDate == default ? "沒有紀錄" : $"{Creator} {CreatedDate:yyyy/MM/dd HH:mm}";

		public string Reviser => Person(ReviserId, ReviserName);

		/// <summary>有姓名時顯示「姓名（編號）」；帳號已經不在時只剩編號</summary>
		public static string Person(int? id, string? name)
			=> id == null ? "－" : id == SystemUserId ? "系統自動" : string.IsNullOrWhiteSpace(name) ? $"編號 {id}" : $"{name}（{id}）";
	}
}
