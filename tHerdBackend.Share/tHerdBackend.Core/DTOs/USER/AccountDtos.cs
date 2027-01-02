using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Core.DTOs.USER
{
	/// <summary>員工清單、會員清單的一列</summary>
	public class AccountRowDto
	{
		public string Id { get; set; } = "";
		public int UserNumberId { get; set; }
		public string? LastName { get; set; }
		public string? FirstName { get; set; }
		public string Name => LastName + FirstName;
		public string? Email { get; set; }
		public string? PhoneNumber { get; set; }
		public bool IsActive { get; set; }
		public DateTime CreatedDate { get; set; }

		/// <summary>只有員工清單會填</summary>
		public string? RoleId { get; set; }

		/// <summary>只有會員清單會填：今天在黑名單裡</summary>
		public bool IsBlocked { get; set; }
	}

	/// <summary>員工清單的查詢條件</summary>
	public class StaffFilterDto
	{
		public string? Keyword { get; set; }
		public string? RoleId { get; set; }
	}

	/// <summary>角色下拉的選項</summary>
	public record RoleOptionDto(string Id, string Name);

	/// <summary>員工、會員、個人資料頁共用的欄位；規則在 UserProfileRules，前台也用同一份</summary>
	public class AccountProfileDto : IValidatableObject
	{
		private const string Required = "{0}必填";

		[BindNever]
		public int UserNumberId { get; set; }

		[Display(Name = "姓")]
		[Required(ErrorMessage = Required)]
		public string? LastName { get; set; }

		[Display(Name = "名")]
		[Required(ErrorMessage = Required)]
		public string? FirstName { get; set; }

		[Display(Name = "電子郵件")]
		[Required(ErrorMessage = Required)]
		public string? Email { get; set; }

		[Display(Name = "電話")]
		public string? PhoneNumber { get; set; }

		[Display(Name = "性別")]
		public string? Gender { get; set; }

		[Display(Name = "生日")]
		[DataType(DataType.Date)]
		public DateTime? BirthDate { get; set; }

		[Display(Name = "地址")]
		public string? Address { get; set; }

		public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
			=> Check().Where(x => x.Error != null).Select(x => new ValidationResult(x.Error, new[] { x.Field }));

		/// <summary>必填以外的檢查，每一欄一個結果。性別可以是舊資料原本的值，存檔時才知道，不在這裡檢查</summary>
		protected virtual IEnumerable<(string Field, string? Error)> Check()
		{
			yield return (nameof(LastName), UserProfileRules.CheckLastName(LastName));
			yield return (nameof(FirstName), UserProfileRules.CheckFirstName(FirstName));
			yield return (nameof(Email), UserProfileRules.CheckEmail(Email));
			yield return (nameof(PhoneNumber), UserProfileRules.CheckPhone(PhoneNumber));
			yield return (nameof(BirthDate), UserProfileRules.CheckBirthDate(BirthDate, TaiwanTime.Today));
			yield return (nameof(Address), UserProfileRules.CheckAddress(Address));
		}
	}

	/// <summary>後台新增（沒有 Id）或修改帳號的表單</summary>
	public class AccountEditDto : AccountProfileDto
	{
		public string? Id { get; set; }
		public string? Version { get; set; }

		[Display(Name = "啟用")]
		public bool IsActive { get; set; } = true;
	}

	public class StaffEditDto : AccountEditDto
	{
		[Display(Name = "角色")]
		[Required(ErrorMessage = "請選擇角色")]
		public string? RoleId { get; set; }

		[BindNever]
		public bool TwoFactorEnabled { get; set; }

		/// <summary>正在看自己的資料，不能在這裡改密碼和關閉雙因素驗證</summary>
		[BindNever]
		public bool IsMe { get; set; }

		[BindNever]
		public List<RoleOptionDto> Roles { get; set; } = new();
	}

	public class MemberEditDto : AccountEditDto
	{
		public const int MaxBlockReasonLength = 100; // USER_BlockHistory.Reason nvarchar(100)
		public const int MaxBlockScopeLength = 50;   // USER_BlockHistory.Scope nvarchar(50)
		public const int MaxTwoFactorReasonLength = 200; // USER_TwoFactorResetHistory.Reason nvarchar(200)

		[BindNever]
		[Display(Name = "會員等級")]
		public string? RankName { get; set; }

		[BindNever]
		public DateOnly? RankExpireDate { get; set; }

		/// <summary>今年的消費，計算等級用</summary>
		[BindNever]
		public decimal RankSpent { get; set; }

		[BindNever]
		public List<RankHistoryDto> RankHistory { get; set; } = [];

		[BindNever]
		public bool TwoFactorEnabled { get; set; }

		/// <summary>後台替會員關閉兩步驟驗證的紀錄，新的在前</summary>
		[BindNever]
		public List<TwoFactorResetDto> TwoFactorResets { get; set; } = [];

		[Display(Name = "列入黑名單")]
		public bool IsBlacklisted { get; set; }

		[Display(Name = "原因")]
		public string? BlockReason { get; set; }

		[Display(Name = "範圍（選填）")]
		public string? BlockScope { get; set; }

		[Display(Name = "開始日期（沒填就是今天）")]
		public DateOnly? BlockStartDate { get; set; }

		[Display(Name = "結束日期（沒填就是一直有效）")]
		public DateOnly? BlockEndDate { get; set; }

		protected override IEnumerable<(string Field, string? Error)> Check()
			=> IsBlacklisted ? base.Check().Concat(CheckBlock()) : base.Check();

		private IEnumerable<(string Field, string? Error)> CheckBlock()
		{
			yield return (nameof(BlockReason),
				string.IsNullOrWhiteSpace(BlockReason) ? "請輸入黑名單原因"
				: BlockReason.Trim().Length > MaxBlockReasonLength ? $"黑名單原因最多 {MaxBlockReasonLength} 字"
				: null);
			yield return (nameof(BlockScope), BlockScope?.Trim().Length > MaxBlockScopeLength ? $"黑名單範圍最多 {MaxBlockScopeLength} 字" : null);
			yield return (nameof(BlockEndDate), BlockEndDate < (BlockStartDate ?? DateOnly.FromDateTime(TaiwanTime.Today)) ? "黑名單結束日不可早於開始日" : null);
		}
	}

	/// <summary>後台替會員關閉過一次兩步驟驗證</summary>
	public record TwoFactorResetDto(DateTime CreatedDate, string By, string Reason);

	/// <summary>員工自己的個人資料</summary>
	public class MyProfileDto : AccountProfileDto
	{
		[BindNever]
		public bool TwoFactorEnabled { get; set; }

		/// <summary>打開頁面時的版本，存檔時資料已經被改過就不覆蓋</summary>
		public string? Version { get; set; }

		[Display(Name = "目前密碼（修改電子郵件時需要）")]
		public string? CurrentPassword { get; set; }
	}

	public class NewPasswordDto
	{
		private const int MaxPasswordLength = 100;

		[Display(Name = "新密碼")]
		[Required(ErrorMessage = "請輸入新密碼")]
		[StringLength(MaxPasswordLength, ErrorMessage = "新密碼最多 {1} 字")]
		[RegularExpression(UserProfileRules.PasswordPattern, ErrorMessage = UserProfileRules.PasswordHint)]
		public string? NewPassword { get; set; }

		[Display(Name = "再次輸入新密碼")]
		[Compare(nameof(NewPassword), ErrorMessage = "兩次輸入的密碼不一致")]
		public string? ConfirmPassword { get; set; }
	}

	/// <summary>超級管理員替員工改密碼</summary>
	public class StaffPasswordDto : NewPasswordDto
	{
		public string? Id { get; set; }
	}

	/// <summary>員工改自己的密碼</summary>
	public class MyPasswordDto : NewPasswordDto
	{
		[Display(Name = "舊密碼")]
		[Required(ErrorMessage = "請輸入舊密碼")]
		public string? OldPassword { get; set; }
	}
}
