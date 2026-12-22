using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	/// <summary>員工清單、會員清單共用的查詢</summary>
	internal static class AccountQueries
	{
		/// <summary>至少有一個 Member 以外的角色</summary>
		public static IQueryable<AspNetUser> Staff(this IQueryable<AspNetUser> users)
			=> users.Where(u => u.Roles.Any(r => r.Name != RoleNames.Member));

		/// <summary>只有 Member 角色（有任何員工角色的不算）</summary>
		public static IQueryable<AspNetUser> Members(this IQueryable<AspNetUser> users)
			=> users.Where(u => u.Roles.Any() && u.Roles.All(r => r.Name == RoleNames.Member));

		/// <summary>姓名（中間有沒有空白都找得到）、Email、電話、編號</summary>
		public static IQueryable<AspNetUser> Search(this IQueryable<AspNetUser> users, string? keyword)
		{
			keyword = keyword?.Trim();
			if (string.IsNullOrEmpty(keyword)) return users;

			var name = keyword.Replace(" ", "");
			int? number = int.TryParse(keyword, out var parsed) ? parsed : null;
			return users.Where(u => (u.LastName + u.FirstName).Contains(name)
				|| (u.Email ?? "").Contains(keyword)
				|| (u.PhoneNumber ?? "").Contains(keyword)
				|| u.UserNumberId == number);
		}

		public static IOrderedQueryable<AspNetUser> SortBy(this IQueryable<AspNetUser> users, ListQuery list) => list.SortBy switch
		{
			"userNumberId" => users.Sort(u => u.UserNumberId, list.Descending),
			"lastName" => users.Sort(u => u.LastName, list.Descending).ThenBy(u => u.FirstName),
			"firstName" => users.Sort(u => u.FirstName, list.Descending),
			"email" => users.Sort(u => u.Email, list.Descending),
			"phoneNumber" => users.Sort(u => u.PhoneNumber, list.Descending),
			"isActive" => users.Sort(u => u.IsActive, list.Descending),
			"createdDate" => users.Sort(u => u.CreatedDate, list.Descending),
			_ => users.OrderByDescending(u => u.CreatedDate)
		};

		public static Task<List<AccountRowDto>> ToRowsAsync(this IOrderedQueryable<AspNetUser> users, ListQuery list, CancellationToken ct)
			=> users.ThenBy(u => u.UserNumberId)
				.Skip(list.Start).Take(list.Length)
				.Select(u => new AccountRowDto
				{
					Id = u.Id,
					UserNumberId = u.UserNumberId,
					LastName = u.LastName,
					FirstName = u.FirstName,
					Email = u.Email,
					PhoneNumber = u.PhoneNumber,
					IsActive = u.IsActive,
					CreatedDate = u.CreatedDate
				})
				.ToListAsync(ct);

		public static void Fill(this AccountProfileDto form, AspNetUser user)
		{
			form.UserNumberId = user.UserNumberId;
			form.LastName = user.LastName;
			form.FirstName = user.FirstName;
			form.Email = user.Email;
			form.PhoneNumber = user.PhoneNumber;
			form.Gender = user.Gender;
			form.BirthDate = user.BirthDate;
			form.Address = user.Address;
			if (form is not AccountEditDto edit) return;
			edit.Id = user.Id;
			edit.Version = user.ConcurrencyStamp;
			edit.IsActive = user.IsActive;
		}
	}
}
