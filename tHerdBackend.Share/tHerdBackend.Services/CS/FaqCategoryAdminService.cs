using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CS;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.CS
{
	public class FaqCategoryAdminService : IFaqCategoryAdminService
	{
		private const string NotFound = "找不到這個分類，可能已經被刪除，請重新整理";
		private const int OrderStep = 1;

		private readonly tHerdDBContext _db;

		public FaqCategoryAdminService(tHerdDBContext db) => _db = db;

		#region 查詢

		public async Task<(int Total, int Filtered, List<FaqCategoryRowDto> Rows)> GetListAsync(string? keyword, ListQuery list, CancellationToken ct = default)
		{
			var categories = _db.CsFaqCategories.AsNoTracking();
			var total = await categories.CountAsync(ct);
			keyword = keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword))
				categories = categories.Where(c => c.CategoryName.Contains(keyword) || c.ParentCategory.CategoryName.Contains(keyword));

			var sorted = list.SortBy switch
			{
				"categoryName" => categories.Sort(c => c.CategoryName, list.Descending),
				"totalFaqs" => categories.Sort(c => c.CsFaqs.Count, list.Descending),
				"tickets" => categories.Sort(c => c.CsTickets.Count, list.Descending),
				"changedDate" => categories.Sort(c => c.RevisedDate ?? c.CreatedDate, list.Descending),
				_ => categories.Sort(c => c.OrderSeq, list.SortBy == "orderSeq" && list.Descending)
			};
			var rows = await sorted.ThenBy(c => c.CategoryId)
				.Skip(list.Start).Take(list.Length)
				.Select(c => new FaqCategoryRowDto
				{
					CategoryId = c.CategoryId,
					CategoryName = c.CategoryName,
					Parent = c.ParentCategory.CategoryName,
					OrderSeq = c.OrderSeq,
					IsActive = c.IsActive,
					ActiveFaqs = c.CsFaqs.Count(f => f.IsActive),
					TotalFaqs = c.CsFaqs.Count,
					Tickets = c.CsTickets.Count,
					ChangedDate = c.RevisedDate ?? c.CreatedDate
				})
				.ToListAsync(ct);
			return (total, await categories.CountAsync(ct), rows);
		}

		public async Task<FaqCategoryFormDto?> GetFormAsync(int? id, CancellationToken ct = default)
		{
			var all = await _db.CsFaqCategories.AsNoTracking().OrderBy(c => c.OrderSeq).ThenBy(c => c.CategoryId).ToListAsync(ct);
			FaqCategoryFormDto form;
			if (id == null)
			{
				form = new FaqCategoryFormDto { OrderSeq = all.Select(c => c.OrderSeq).DefaultIfEmpty(0).Max() + OrderStep };
			}
			else
			{
				var category = all.Find(c => c.CategoryId == id);
				if (category == null) return null;
				form = new FaqCategoryFormDto
				{
					CategoryId = category.CategoryId,
					Version = VersionOf(category),
					CategoryName = category.CategoryName,
					ParentCategoryId = category.ParentCategoryId,
					OrderSeq = category.OrderSeq,
					IsActive = category.IsActive,
					CreatedDate = category.CreatedDate,
					RevisedDate = category.RevisedDate
				};
			}

			var parents = all.ToDictionary(c => c.CategoryId, c => c.ParentCategoryId);
			form.Parents = all.Where(c => id == null || !IsUnder(parents, c.CategoryId, id.Value))
				.Select(c => new FaqCategoryOptionDto(c.CategoryId, c.CategoryName, c.IsActive))
				.ToList();
			return form;
		}

		private static long VersionOf(CsFaqCategory category) => (category.RevisedDate ?? category.CreatedDate).Ticks;

		/// <summary>candidate 是不是 id 自己，或在它底下（沿著上層往上走，最多走分類數那麼多步）</summary>
		private static bool IsUnder(Dictionary<int, int?> parents, int candidate, int id)
		{
			int? cursor = candidate;
			for (var steps = 0; cursor != null && steps <= parents.Count; steps++)
			{
				if (cursor == id) return true;
				cursor = parents.GetValueOrDefault(cursor.Value);
			}
			return false;
		}

		#endregion

		#region 存檔

		public Task<(string Message, List<FieldError> Errors)> SaveAsync(FaqCategoryEditDto form, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var name = form.CategoryName.Trim();
				// 名稱與上下層要和所有分類比對，存檔期間別人不能改
				var all = await _db.CsFaqCategories.FromSql($"SELECT * FROM CS_FaqCategory WITH (UPDLOCK, HOLDLOCK)").ToListAsync(ct);
				CsFaqCategory? category = null;
				if (form.CategoryId != 0)
				{
					category = all.Find(c => c.CategoryId == form.CategoryId) ?? throw new UserFacingException(NotFound);
					if (VersionOf(category) != form.Version)
						throw new UserFacingException(UserFacingException.ChangedByOthers);
				}

				var errors = new List<FieldError>();
				if (all.Any(c => c.CategoryId != form.CategoryId && string.Equals(c.CategoryName, name, StringComparison.OrdinalIgnoreCase)))
					errors.Add(new FieldError(nameof(form.CategoryName), "已經有同名的分類"));
				var parents = all.ToDictionary(c => c.CategoryId, c => c.ParentCategoryId);
				if (form.ParentCategoryId is { } parentId)
				{
					if (!parents.ContainsKey(parentId)) errors.Add(new FieldError(nameof(form.ParentCategoryId), "這個上層分類已經被刪除，請換一個"));
					else if (category != null && IsUnder(parents, parentId, category.CategoryId)) errors.Add(new FieldError(nameof(form.ParentCategoryId), "上層分類不能是自己或自己底下的分類"));
				}
				if (errors.Count > 0) return ("", errors);

				var now = TaiwanTime.Now;
				var turnedOff = category?.IsActive == true && !form.IsActive;
				if (category == null)
				{
					category = new CsFaqCategory { CreatedDate = now };
					_db.CsFaqCategories.Add(category);
				}
				else
				{
					category.RevisedDate = now;
				}
				category.CategoryName = name;
				category.ParentCategoryId = form.ParentCategoryId;
				category.OrderSeq = form.OrderSeq!.Value;
				category.IsActive = form.IsActive;
				await _db.SaveChangesAsync(ct);
				return ($"分類「{name}」已儲存" + (turnedOff ? await WhatHidesAsync(category.CategoryId, ct) : ""), errors);
			}, ct);

		private async Task<string> WhatHidesAsync(int id, CancellationToken ct)
		{
			var count = await _db.CsFaqs.CountAsync(f => f.CategoryId == id && f.IsActive, ct);
			return (count == 0 ? "" : $"\n底下 {count} 筆啟用中的 FAQ，前台也跟著不顯示") + "\n客戶填寫客服表單時，選不到這個分類";
		}

		public async Task SetOrderAsync(int id, int orderSeq, CancellationToken ct = default)
		{
			var now = TaiwanTime.Now;
			if (await _db.CsFaqCategories.Where(c => c.CategoryId == id)
					.ExecuteUpdateAsync(set => set.SetProperty(c => c.OrderSeq, orderSeq).SetProperty(c => c.RevisedDate, now), ct) == 0)
				throw new UserFacingException(NotFound);
		}

		public async Task<string> SetActiveAsync(int id, bool isActive, CancellationToken ct = default)
		{
			var now = TaiwanTime.Now;
			if (await _db.CsFaqCategories.Where(c => c.CategoryId == id)
					.ExecuteUpdateAsync(set => set.SetProperty(c => c.IsActive, isActive).SetProperty(c => c.RevisedDate, now), ct) == 0)
				throw new UserFacingException(NotFound);
			return isActive ? "已啟用" : "已停用";
		}

		public async Task<string> DeleteAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
		{
			var categories = await _db.CsFaqCategories.AsNoTracking()
				.Where(c => ids.Contains(c.CategoryId))
				.Select(c => new { c.CategoryId, c.CategoryName, Faqs = c.CsFaqs.Count, Tickets = c.CsTickets.Count, Children = c.InverseParentCategory.Count })
				.ToListAsync(ct);
			if (categories.Count == 0) throw new UserFacingException(NotFound);

			var removable = categories.Where(c => c.Faqs + c.Tickets + c.Children == 0).Select(c => c.CategoryId).ToList();
			var kept = categories.Where(c => c.Faqs + c.Tickets + c.Children > 0)
				.Select(c => $"「{c.CategoryName}」底下有 " + string.Join('、', new[] { (c.Faqs, "筆 FAQ"), (c.Tickets, "張工單"), (c.Children, "個子分類") }
					.Where(part => part.Item1 > 0).Select(part => $"{part.Item1} {part.Item2}")))
				.ToList();
			var reason = kept.Count == 0 ? "" : $"{string.Join('\n', kept)}\n這些不能刪除，不要顯示的話請改用停用";
			if (removable.Count == 0) throw new UserFacingException(reason);
			try
			{
				await _db.CsFaqCategories.Where(c => removable.Contains(c.CategoryId)).ExecuteDeleteAsync(ct);
			}
			catch (Exception ex) when (SqlErrors.IsForeignKey(ex))
			{
				throw new UserFacingException("分類剛好被用到了，請重新整理後再試");
			}
			return $"已刪除 {removable.Count} 個分類" + (reason.Length == 0 ? "" : "\n" + reason);
		}

		#endregion
	}
}
