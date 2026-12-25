using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.DTOs.CNT;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.CNT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.CNT
{
	public class TagAdminService : ITagAdminService
	{
		private const string NotFound = "找不到這個標籤，可能已經被刪除，請重新整理";
		private const int MaxArticlesShown = 50;
		private const int MaxReviserLength = 50;

		/// <summary>清單一頁最多 100 筆，一次最多就是勾選一整頁</summary>
		private const int MaxProductsPerSave = 100;

		private readonly tHerdDBContext _db;
		private readonly ICurrentUser _user;

		public TagAdminService(tHerdDBContext db, ICurrentUser user)
		{
			_db = db;
			_user = user;
		}

		public async Task<(int Total, int Filtered, List<TagRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(TagFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var tags = _db.CntTags.AsNoTracking();
			var total = await tags.CountAsync(ct);
			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword)) tags = tags.Where(t => t.TagName.Contains(keyword));

			var active = await tags.CountAsync(t => t.IsActive, ct);
			var all = await tags.CountAsync(ct);
			var counts = new Dictionary<string, int> { [TagFilter.All] = all, [TagFilter.Active] = active, [TagFilter.Inactive] = all - active };
			var current = counts.ContainsKey(filter.Tab ?? "") ? filter.Tab! : TagFilter.All;
			if (current != TagFilter.All) tags = tags.Where(t => t.IsActive == (current == TagFilter.Active));

			var sorted = list.SortBy switch
			{
				"articles" => tags.Sort(t => t.CntPageTags.Count, list.Descending),
				"products" => tags.Sort(t => t.CntProductTags.Count, list.Descending),
				"revisedDate" => tags.Sort(t => t.RevisedDate, list.Descending),
				_ => tags.Sort(t => t.TagName, list.SortBy == "tagName" && list.Descending)
			};
			var rows = await sorted.ThenByDescending(t => t.TagId)
				.Skip(list.Start).Take(list.Length)
				.Select(t => new TagRowDto
				{
					TagId = t.TagId,
					TagName = t.TagName,
					Articles = t.CntPageTags.Count,
					Products = t.CntProductTags.Count,
					IsActive = t.IsActive,
					Reviser = t.Revisor,
					RevisedDate = t.RevisedDate
				})
				.ToListAsync(ct);
			return (total, counts[current], rows, counts);
		}

		public async Task<TagFormDto?> GetFormAsync(int? id, CancellationToken ct = default)
		{
			if (id == null) return new TagFormDto();
			var tag = await _db.CntTags.AsNoTracking().FirstOrDefaultAsync(t => t.TagId == id, ct);
			return tag == null ? null : new TagFormDto
			{
				TagId = tag.TagId,
				Version = VersionOf(tag),
				TagName = tag.TagName,
				IsActive = tag.IsActive,
				ArticleCount = await _db.CntPageTags.CountAsync(t => t.TagId == id, ct),
				ProductCount = await _db.CntProductTags.CountAsync(t => t.TagId == id, ct),
				Articles = await _db.CntPageTags.AsNoTracking().Where(t => t.TagId == id)
					.OrderByDescending(t => t.PageId).Take(MaxArticlesShown)
					.Select(t => new TagArticleDto(t.PageId, t.Page.Title, t.Page.Status)).ToListAsync(ct)
			};
		}

		private static string VersionOf(CntTag tag) => ContentVersion.Of(tag.TagName, tag.IsActive);

		private string Reviser
		{
			get
			{
				var name = _user.FullName ?? _user.Email ?? "";
				return name.Length > MaxReviserLength ? name[..MaxReviserLength] : name;
			}
		}

		public async Task<(string Message, List<FieldError> Errors)> SaveAsync(TagEditDto form, CancellationToken ct = default)
		{
			var name = form.TagName.Trim();
			CntTag? tag = null;
			if (form.TagId != 0)
			{
				tag = await _db.CntTags.FirstOrDefaultAsync(t => t.TagId == form.TagId, ct) ?? throw new UserFacingException(NotFound);
				if (VersionOf(tag) != form.Version) throw new UserFacingException(UserFacingException.ChangedByOthers);
			}

			var duplicate = new List<FieldError> { new(nameof(form.TagName), "已經有同名的標籤") };
			if (await _db.CntTags.AnyAsync(t => t.TagName == name && t.TagId != form.TagId, ct)) return ("", duplicate);

			if (tag == null)
			{
				tag = new CntTag();
				_db.CntTags.Add(tag);
			}
			tag.TagName = name;
			tag.IsActive = form.IsActive;
			tag.Revisor = Reviser;
			tag.RevisedDate = TaiwanTime.Now;
			try
			{
				await _db.SaveChangesAsync(ct);
			}
			catch (Exception ex) when (SqlErrors.IsDuplicate(ex))
			{
				return ("", duplicate);
			}
			return ($"標籤「{name}」已儲存", []);
		}

		public async Task<string> SetActiveAsync(int id, bool isActive, CancellationToken ct = default)
		{
			var (now, reviser) = (TaiwanTime.Now, Reviser);
			if (await _db.CntTags.Where(t => t.TagId == id)
					.ExecuteUpdateAsync(set => set.SetProperty(t => t.IsActive, isActive).SetProperty(t => t.Revisor, reviser).SetProperty(t => t.RevisedDate, now), ct) == 0)
				throw new UserFacingException(NotFound);
			return isActive ? "已啟用" : "已停用";
		}

		public async Task<string> DeleteAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default)
		{
			var tags = await _db.CntTags.AsNoTracking().Where(t => ids.Contains(t.TagId))
				.Select(t => new { t.TagId, t.TagName, Articles = t.CntPageTags.Count, Products = t.CntProductTags.Count })
				.ToListAsync(ct);
			if (tags.Count == 0) throw new UserFacingException(NotFound);

			var kept = tags.Where(t => t.Articles + t.Products > 0).Select(t => $"「{t.TagName}」還有 {t.Articles} 篇文章、{t.Products} 個商品在用").ToList();
			var reason = kept.Count == 0 ? "" : $"{string.Join('\n', kept)}\n這些不能刪除，不要再用的話請改用停用";
			var removable = tags.Where(t => t.Articles + t.Products == 0).Select(t => t.TagId).ToList();
			if (removable.Count == 0) throw new UserFacingException(reason);

			// 商品的標籤紀錄會跟著標籤一起被資料庫刪掉，所以刪除時再確認一次沒有商品在用
			var deleted = await _db.CntTags.Where(t => removable.Contains(t.TagId) && !t.CntPageTags.Any() && !t.CntProductTags.Any()).ExecuteDeleteAsync(ct);
			return $"已刪除 {deleted} 個標籤" + (reason.Length == 0 ? "" : "\n" + reason);
		}

		#region 標籤的商品

		public Task<TagProductsPageDto?> GetProductsPageAsync(int id, CancellationToken ct = default)
			=> _db.CntTags.AsNoTracking().Where(t => t.TagId == id)
				.Select(t => new TagProductsPageDto(t.TagId, t.TagName, t.IsActive, t.CntProductTags.Any())).FirstOrDefaultAsync(ct);

		public async Task<(int Total, int Filtered, List<TagProductRowDto> Rows, Dictionary<string, int> Counts)> GetProductsAsync(TagProductFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var products = _db.ProdProducts.AsNoTracking();
			var total = await products.CountAsync(ct);
			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword))
			{
				var productId = int.TryParse(keyword, out var number) ? number : 0;
				products = products.Where(p => p.ProductName.Contains(keyword) || p.ProductId == productId);
			}
			if (filter.BrandId is { } brandId) products = products.Where(p => p.BrandId == brandId);
			if (filter.ProductTypeId is { } typeId) products = products.Where(p => p.ProdProductTypes.Any(t => t.ProductTypeId == typeId));
			if (filter.IsPublished is { } isPublished) products = products.Where(p => p.IsPublished == isPublished);

			var all = await products.CountAsync(ct);
			var added = await products.CountAsync(p => p.CntProductTags.Any(t => t.TagId == filter.TagId), ct);
			var counts = new Dictionary<string, int> { [TagProductFilter.Added] = added, [TagProductFilter.NotAdded] = all - added };
			var isAdded = filter.Tab != TagProductFilter.NotAdded;
			products = products.Where(p => p.CntProductTags.Any(t => t.TagId == filter.TagId) == isAdded);

			var sorted = list.SortBy switch
			{
				"productId" => products.Sort(p => p.ProductId, list.Descending),
				"brandName" => products.Sort(p => p.Brand.BrandName, list.Descending),
				"isPublished" => products.Sort(p => p.IsPublished, list.Descending),
				_ => products.Sort(p => p.ProductName, list.Descending)
			};
			var rows = await sorted.ThenByDescending(p => p.ProductId)
				.Skip(list.Start).Take(list.Length)
				.Select(p => new TagProductRowDto
				{
					ProductId = p.ProductId,
					ProductName = p.ProductName,
					BrandName = p.Brand.BrandName,
					IsPublished = p.IsPublished,
					IsAdded = isAdded
				})
				.ToListAsync(ct);
			return (total, isAdded ? added : all - added, rows, counts);
		}

		public Task<string> AddProductsAsync(int id, IReadOnlyCollection<int> productIds, CancellationToken ct = default)
			=> ChangeProductsAsync(id, productIds, async ids =>
			{
				var found = await _db.ProdProducts.Where(p => ids.Contains(p.ProductId))
					.Select(p => new { p.ProductId, IsAdded = p.CntProductTags.Any(t => t.TagId == id) }).ToListAsync(ct);
				var now = TaiwanTime.Now;
				var added = found.Where(p => !p.IsAdded).Select(p => new CntProductTag
				{
					TagId = id,
					ProductId = p.ProductId,
					IsVisible = true,
					Creator = _user.UserNumberId,
					CreatedDate = now
				}).ToList();
				_db.CntProductTags.AddRange(added);

				var message = added.Count == 0 ? "沒有加入新的商品" : $"已加入 {added.Count} 個商品";
				if (found.Count > added.Count) message += $"\n{found.Count - added.Count} 個原本就在這個標籤裡";
				if (ids.Count > found.Count) message += $"\n{ids.Count - found.Count} 個找不到，可能已經被刪除";
				return (added.Count, message);
			}, ct);

		public Task<string> RemoveProductsAsync(int id, IReadOnlyCollection<int> productIds, CancellationToken ct = default)
			=> ChangeProductsAsync(id, productIds, async ids =>
			{
				var removed = await _db.CntProductTags.Where(t => t.TagId == id && ids.Contains(t.ProductId)).ExecuteDeleteAsync(ct);
				return (removed, removed == 0 ? "這些商品已經不在這個標籤裡" : $"已移除 {removed} 個商品");
			}, ct);

		/// <summary>鎖住標籤再改它的商品：兩個人同時加入同一個商品、或剛好有人在刪除標籤時，才不會互相衝突</summary>
		private Task<string> ChangeProductsAsync(int id, IReadOnlyCollection<int> productIds, Func<List<int>, Task<(int Count, string Message)>> change, CancellationToken ct)
			=> _db.InTransactionAsync(async () =>
			{
				var ids = productIds.Distinct().ToList();
				if (ids.Count == 0) throw new UserFacingException("請先勾選商品");
				if (ids.Count > MaxProductsPerSave) throw new UserFacingException($"一次最多 {MaxProductsPerSave} 個商品");

				var tag = await _db.CntTags.FromSql($"SELECT * FROM CNT_Tag WITH (UPDLOCK) WHERE TagId = {id}").FirstOrDefaultAsync(ct)
					?? throw new UserFacingException(NotFound);
				var (count, message) = await change(ids);
				if (count > 0) (tag.Revisor, tag.RevisedDate) = (Reviser, TaiwanTime.Now);
				await _db.SaveChangesAsync(ct);
				return message;
			}, ct);

		#endregion
	}
}
