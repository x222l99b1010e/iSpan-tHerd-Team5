using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace tHerdBackend.Core.DTOs.USER
{
	/// <summary>角色清單的一列</summary>
	public class RoleRowDto
	{
		public string Id { get; set; } = "";
		public string? Name { get; set; }
		public string? Description { get; set; }
		public DateTime CreatedDate { get; set; }
		public int ModuleCount { get; set; }
		public bool IsSuperAdmin { get; set; }
	}

	public class RoleEditDto
	{
		private const int MaxNameLength = 50;
		private const int MaxDescriptionLength = 100; // AspNetRoles.Description nvarchar(100)

		/// <summary>新增時是空的</summary>
		public string? Id { get; set; }
		public string? Version { get; set; }

		[Display(Name = "角色名稱")]
		[Required(ErrorMessage = "請輸入角色名稱")]
		[StringLength(MaxNameLength, ErrorMessage = "角色名稱最多 {1} 字")]
		public string? Name { get; set; }

		[Display(Name = "描述（選填）")]
		[StringLength(MaxDescriptionLength, ErrorMessage = "描述最多 {1} 字")]
		public string? Description { get; set; }
	}

	/// <summary>角色可以用哪些模組：Modules 是勾選的模組代碼</summary>
	public class RoleModulesDto
	{
		public string? RoleId { get; set; }

		/// <summary>打開視窗時勾選的內容，存檔時已經被別人改過就不覆蓋</summary>
		public string? Version { get; set; }
		public List<string> Modules { get; set; } = new();

		[BindNever]
		public List<RoleModuleOptionDto> Options { get; set; } = new();
	}

	public record RoleModuleOptionDto(string Code, string Name);
}
