using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.SUP.Supplier;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.SUP
{
	public class SupplierService : ISupplierService
	{
		private const string NotFound = "找不到這個供應商，可能已經被刪除，請重新整理";
		private const string InUse = "這個供應商還有品牌，不能刪除。不再往來的供應商請改用停用";

		private readonly tHerdDBContext _db;

		public SupplierService(tHerdDBContext db) => _db = db;

		public async Task<(int Total, int Filtered, List<SupplierRowDto> Rows)> GetListAsync(ListQuery list, CancellationToken ct = default)
		{
			var query = _db.SupSuppliers.AsNoTracking();
			var total = await query.CountAsync(ct);

			if (list.Keyword is { } keyword)
			{
				query = query.Where(s => s.SupplierName.Contains(keyword) || s.ContactName.Contains(keyword)
					|| s.Phone.Contains(keyword) || s.Email.Contains(keyword));
			}
			var filtered = list.Keyword == null ? total : await query.CountAsync(ct);

			var ordered = list.SortBy switch
			{
				"supplierName" => query.Sort(s => s.SupplierName, list.Descending),
				"contactName" => query.Sort(s => s.ContactName, list.Descending),
				"phone" => query.Sort(s => s.Phone, list.Descending),
				"email" => query.Sort(s => s.Email, list.Descending),
				"isActive" => query.Sort(s => s.IsActive, list.Descending),
				_ => query.Sort(s => s.SupplierId, list.Descending)
			};

			var rows = await ordered.ThenBy(s => s.SupplierId)
				.Skip(list.Start).Take(list.Length)
				.Select(s => new SupplierRowDto
				{
					SupplierId = s.SupplierId,
					SupplierName = s.SupplierName,
					ContactName = s.ContactName,
					Phone = s.Phone,
					Email = s.Email,
					IsActive = s.IsActive
				})
				.ToListAsync(ct);

			return (total, filtered, rows);
		}

		public Task<List<SupplierOptionDto>> GetOptionsAsync(CancellationToken ct = default)
			=> _db.SupSuppliers.AsNoTracking()
				.OrderByDescending(s => s.IsActive).ThenBy(s => s.SupplierName).ThenBy(s => s.SupplierId)
				.Select(s => new SupplierOptionDto(s.SupplierId, s.SupplierName ?? "", s.IsActive))
				.ToListAsync(ct);

		public Task<SupplierDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default)
			=> _db.SupSuppliers.AsNoTracking()
				.Where(s => s.SupplierId == id)
				.Select(s => new SupplierDetailsDto
				{
					SupplierId = s.SupplierId,
					SupplierName = s.SupplierName,
					ContactName = s.ContactName,
					Phone = s.Phone,
					Email = s.Email,
					IsActive = s.IsActive,
					BrandNames = s.SupBrands.OrderBy(b => b.BrandName).Select(b => b.BrandName).ToList(),
					Audit = new AuditInfoDto
					{
						CreatorId = s.Creator,
						CreatorName = _db.AspNetUsers.Where(u => u.UserNumberId == s.Creator).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
						CreatedDate = s.CreatedDate,
						ReviserId = s.Reviser,
						ReviserName = _db.AspNetUsers.Where(u => u.UserNumberId == s.Reviser).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
						RevisedDate = s.RevisedDate
					}
				})
				.FirstOrDefaultAsync(ct);

		public async Task<SupplierEditDto?> GetForEditAsync(int id, CancellationToken ct = default)
		{
			var supplier = await _db.SupSuppliers.AsNoTracking().FirstOrDefaultAsync(s => s.SupplierId == id, ct);
			return supplier == null ? null : new SupplierEditDto
			{
				SupplierId = supplier.SupplierId,
				Version = (supplier.RevisedDate ?? supplier.CreatedDate).Ticks,
				SupplierName = supplier.SupplierName ?? "",
				ContactName = supplier.ContactName ?? "",
				Phone = supplier.Phone,
				Email = supplier.Email,
				IsActive = supplier.IsActive
			};
		}

		public async Task SaveAsync(SupplierEditDto form, int userId, CancellationToken ct = default)
		{
			var name = form.SupplierName.Trim();
			var contact = form.ContactName.Trim();
			var phone = form.Phone.Trim();
			var email = form.Email.Trim();
			var now = TaiwanTime.Now;

			if (await _db.SupSuppliers.AnyAsync(s => s.SupplierName == name && s.SupplierId != form.SupplierId, ct)
				&& !await _db.SupSuppliers.AnyAsync(s => s.SupplierId == form.SupplierId && s.SupplierName == name, ct))
				throw new UserFacingException($"已經有名稱是「{name}」的供應商");

			if (form.SupplierId == 0)
			{
				_db.SupSuppliers.Add(new SupSupplier
				{
					SupplierName = name,
					ContactName = contact,
					Phone = phone,
					Email = email,
					IsActive = form.IsActive,
					Creator = userId,
					CreatedDate = now
				});
				await _db.SaveChangesAsync(ct);
				return;
			}

			// 條件帶上打開表單時的異動時間：中間被別人改過就一筆都不會更新
			var version = new DateTime(form.Version);
			var updated = await _db.SupSuppliers
				.Where(s => s.SupplierId == form.SupplierId && (s.RevisedDate ?? s.CreatedDate) == version)
				.ExecuteUpdateAsync(set => set
					.SetProperty(s => s.SupplierName, name)
					.SetProperty(s => s.ContactName, contact)
					.SetProperty(s => s.Phone, phone)
					.SetProperty(s => s.Email, email)
					.SetProperty(s => s.IsActive, form.IsActive)
					.SetProperty(s => s.Reviser, userId)
					.SetProperty(s => s.RevisedDate, now), ct);
			if (updated > 0) return;

			throw new UserFacingException(await _db.SupSuppliers.AnyAsync(s => s.SupplierId == form.SupplierId, ct)
				? UserFacingException.ChangedByOthers
				: NotFound);
		}

		public async Task SetActiveAsync(int id, bool isActive, int userId, CancellationToken ct = default)
		{
			var now = TaiwanTime.Now;
			var updated = await _db.SupSuppliers.Where(s => s.SupplierId == id)
				.ExecuteUpdateAsync(set => set
					.SetProperty(s => s.IsActive, isActive)
					.SetProperty(s => s.Reviser, userId)
					.SetProperty(s => s.RevisedDate, now), ct);
			if (updated == 0) throw new UserFacingException(NotFound);
		}

		public async Task DeleteAsync(int id, CancellationToken ct = default)
		{
			if (await _db.SupBrands.AnyAsync(b => b.SupplierId == id, ct)) throw new UserFacingException(InUse);
			try
			{
				if (await _db.SupSuppliers.Where(s => s.SupplierId == id).ExecuteDeleteAsync(ct) == 0)
					throw new UserFacingException(NotFound);
			}
			catch (Exception ex) when (SqlErrors.IsForeignKey(ex))
			{
				// 檢查完到刪除之間，別人剛好把品牌掛上來
				throw new UserFacingException(InUse);
			}
		}
	}
}
