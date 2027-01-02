using System.Text.RegularExpressions;

namespace tHerdBackend.Core.Utilities
{
	/// <summary>
	/// 會員、員工個人資料的欄位規則（長度是 AspNetUsers 欄位的字數）；前台、後台共用
	/// </summary>
	public static class UserProfileRules
	{
		public const int MaxNameLength = 20;
		public const int MaxAddressLength = 100;
		public const int MaxPhoneLength = 20;
		public const int MaxEmailLength = 256;
		public const int MaxPasswordLength = 100;

		/// <summary>帳號（就是電子郵件）可以用的字元，信箱 @ 前面允許的符號都在裡面。前台、後台的 Identity 設定共用</summary>
		public const string UserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+'!#$%&*/=?^`{|}~";

		/// <summary>密碼規則的說明與樣式，和 Program.cs 的 Identity 密碼設定一致（最後由 Identity 檢查，畫面只先提醒）</summary>
		public const string PasswordHint = "密碼需至少 8 碼，並同時包含英文大寫、英文小寫、數字與符號（例如 ! @ #）。";
		public const string PasswordPattern = "^(?=.*[a-z])(?=.*[A-Z])(?=.*[0-9])(?=.*[^A-Za-z0-9]).{8,}$";

		/// <summary>性別選項：畫面的下拉與後端檢查都用這一份</summary>
		public static readonly IReadOnlyList<string> Genders = new[] { "男", "女", "不透露" };
		public const string DefaultGender = "不透露";

		private const string DeletedEmailDomain = "@deleted.invalid";

		/// <summary>已刪除帳戶的姓與名</summary>
		public const string DeletedLastName = "已刪除";
		public const string DeletedFirstName = "會員";

		private const int MinPhoneDigits = 8;

		private static readonly Regex PhonePattern = new(@"^[0-9+\-\s()#]{1,20}$", RegexOptions.Compiled, TimeSpan.FromSeconds(1));

		public static string? CheckLastName(string? value) => CheckName("姓", value);

		public static string? CheckFirstName(string? value) => CheckName("名", value);

		private static string? CheckName(string label, string? value)
		{
			if (string.IsNullOrWhiteSpace(value)) return $"{label}必填";
			return value.Trim().Length > MaxNameLength ? $"{label}最多 {MaxNameLength} 字" : null;
		}

		public static string? CheckEmail(string? email)
		{
			if (string.IsNullOrWhiteSpace(email)) return "請填寫電子郵件";
			var e = email.Trim();
			if (e.Length > MaxEmailLength) return $"電子郵件最多 {MaxEmailLength} 字";
			if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(e)) return "電子郵件格式不正確";
			if (IsDeletedEmail(e)) return "這個網域保留給已刪除的帳戶，請換一個信箱";
			return null;
		}

		/// <summary>已刪除帳戶的信箱：欄位必填而且不能重複，用收不到信的網域代替（.invalid 不會有人註冊）</summary>
		public static string DeletedEmail(int userNumberId) => $"deleted-{userNumberId}{DeletedEmailDomain}";

		public static bool IsDeletedEmail(string? email) => email?.EndsWith(DeletedEmailDomain, StringComparison.OrdinalIgnoreCase) == true;

		/// <summary>公開顯示的姓名：王○明、王○、J***；帳號已經刪除或沒有姓名時是「會員」</summary>
		public static string MaskName(string? lastName, string? firstName)
		{
			var name = $"{lastName}{firstName}".Trim();
			if (name.Length == 0 || lastName == DeletedLastName) return "會員";

			var letters = name.EnumerateRunes().Select(r => r.ToString()).ToList();
			if (letters[0].Length == 1 && char.IsAsciiLetter(letters[0][0])) return letters[0] + "***";
			return letters.Count <= 2
				? letters[0] + "○"
				: letters[0] + new string('○', letters.Count - 2) + letters[^1];
		}

		public static string? CheckPhone(string? phone)
		{
			if (string.IsNullOrWhiteSpace(phone)) return null;
			if (!PhonePattern.IsMatch(phone.Trim())) return $"電話只能有數字、+、-、括號與空白，最多 {MaxPhoneLength} 字";
			return phone.Count(char.IsAsciiDigit) >= MinPhoneDigits ? null : $"電話至少要有 {MinPhoneDigits} 個數字";
		}

		public static string? CheckAddress(string? address)
			=> address != null && address.Trim().Length > MaxAddressLength ? $"地址最多 {MaxAddressLength} 字" : null;

		/// <summary>性別：選項之一；和原本存的值相同也接受（舊資料有 Male、N/A 等）</summary>
		public static string? CheckGender(string? gender, string? current)
		{
			if (string.IsNullOrWhiteSpace(gender)) return null;
			var g = gender.Trim();
			return Genders.Contains(g) || g == current ? null : $"性別只能是 {string.Join("、", Genders)}";
		}

		public static string? CheckBirthDate(DateTime? birthDate, DateTime today)
		{
			if (birthDate == null) return null;
			if (birthDate.Value.Date > today.Date) return "生日不可晚於今天";
			if (birthDate.Value.Year < 1900) return "生日不可早於 1900 年";
			return null;
		}

		/// <summary>一次檢查全部欄位，回第一個錯誤</summary>
		public static string? CheckProfile(string? lastName, string? firstName, string? phone, string? address,
			string? gender, string? currentGender, DateTime? birthDate, DateTime today)
			=> CheckLastName(lastName)
			   ?? CheckFirstName(firstName)
			   ?? CheckPhone(phone)
			   ?? CheckAddress(address)
			   ?? CheckGender(gender, currentGender)
			   ?? CheckBirthDate(birthDate, today);
	}
}
