using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.Models;
using tHerdBackend.Services.Common.SYS;

namespace tHerdBackend.Services.SUP
{
	public class BrandAdminService : IBrandAdminService
	{
		private const string NotFound = "找不到這個品牌，可能已經被刪除，請重新整理";
		private const string InUse = "這個品牌已經有商品、收藏、訂單優惠或前台內容，不能刪除。不再販售的品牌請改用停用";

		private readonly tHerdDBContext _db;

		public BrandAdminService(tHerdDBContext db) => _db = db;

		private static DateOnly Today => DateOnly.FromDateTime(TaiwanTime.Today);

		#region 清單與明細

		public async Task<(int Total, int Filtered, List<BrandRowDto> Rows)> GetListAsync(BrandFilter filter, ListQuery list, CancellationToken ct = default)
		{
			var total = await _db.SupBrands.CountAsync(ct);
			var query = Filter(_db.SupBrands.AsNoTracking(), filter);
			var filtered = await query.CountAsync(ct);

			var rows = await Sort(query, list)
				.Skip(list.Start).Take(list.Length)
				.Select(b => new BrandRowDto
				{
					BrandId = b.BrandId,
					BrandName = b.BrandName,
					BrandCode = b.BrandCode,
					SupplierId = b.SupplierId,
					SupplierName = b.Supplier.SupplierName,
					IsFeatured = b.IsFeatured,
					IsActive = b.IsActive,
					Discount = new BrandDiscountInfoDto { Rate = b.DiscountRate, StartDate = b.StartDate, EndDate = b.EndDate },
					LayoutVersion = b.SupBrandLayoutConfigs.Where(l => l.IsActive).Select(l => l.LayoutVersion).FirstOrDefault(),
					PublishedCount = b.ProdProducts.Count(p => p.IsPublished)
				})
				.ToListAsync(ct);
			return (total, filtered, rows);
		}

		private static IQueryable<SupBrand> Filter(IQueryable<SupBrand> query, BrandFilter filter)
		{
			var today = Today;
			if (filter.Keyword?.Trim() is { Length: > 0 } keyword)
				query = query.Where(b => b.BrandName.Contains(keyword) || b.BrandCode.Contains(keyword) || b.Supplier.SupplierName.Contains(keyword));
			if (filter.SupplierId is { } supplierId) query = query.Where(b => b.SupplierId == supplierId);
			if (filter.Active is { } active) query = query.Where(b => b.IsActive == active);
			if (filter.Featured is { } featured) query = query.Where(b => b.IsFeatured == featured);
			if (filter.Discount is not { } state) return query;

			// 和 BrandDiscountInfoDto.State 同一套規則
			if (state == BrandDiscountState.None)
				return query.Where(b => b.DiscountRate == null || b.DiscountRate <= 0 || b.DiscountRate >= 1 || b.StartDate == null || b.EndDate == null);
			query = query.Where(b => b.DiscountRate > 0 && b.DiscountRate < 1 && b.StartDate != null && b.EndDate != null);
			return state switch
			{
				BrandDiscountState.Upcoming => query.Where(b => b.StartDate > today),
				BrandDiscountState.Ended => query.Where(b => b.EndDate < today),
				_ => query.Where(b => b.StartDate <= today && b.EndDate >= today)
			};
		}

		private static IQueryable<SupBrand> Sort(IQueryable<SupBrand> query, ListQuery list)
		{
			var today = Today;
			// 折扣欄：進行中、尚未開始、已結束、沒有設定，同一種再依結束日
			Expression<Func<SupBrand, int>> discountOrder = b =>
				b.DiscountRate == null || b.DiscountRate <= 0 || b.DiscountRate >= 1 || b.StartDate == null || b.EndDate == null ? 3
				: b.EndDate < today ? 2
				: b.StartDate > today ? 1
				: 0;
			var ordered = list.SortBy switch
			{
				"brandName" => query.Sort(b => b.BrandName, list.Descending),
				"brandCode" => query.Sort(b => b.BrandCode, list.Descending),
				"supplierName" => query.Sort(b => b.Supplier.SupplierName, list.Descending),
				"discount" => query.Sort(discountOrder, list.Descending).ThenBy(b => b.EndDate),
				"layoutVersion" => query.Sort(b => b.SupBrandLayoutConfigs.Where(l => l.IsActive).Select(l => l.LayoutVersion).FirstOrDefault(), list.Descending),
				"isFeatured" => query.Sort(b => b.IsFeatured, list.Descending),
				"isActive" => query.Sort(b => b.IsActive, list.Descending),
				_ => query.Sort(b => b.BrandId, list.Descending)
			};
			return ordered.ThenBy(b => b.BrandId);
		}

		public Task<BrandDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default)
			=> _db.SupBrands.AsNoTracking()
				.Where(b => b.BrandId == id)
				.Select(b => new BrandDetailsDto
				{
					BrandId = b.BrandId,
					BrandName = b.BrandName,
					BrandCode = b.BrandCode,
					SupplierId = b.SupplierId,
					SupplierName = b.Supplier.SupplierName,
					IsFeatured = b.IsFeatured,
					IsActive = b.IsActive,
					Discount = new BrandDiscountInfoDto { Rate = b.DiscountRate, StartDate = b.StartDate, EndDate = b.EndDate },
					LayoutVersion = b.SupBrandLayoutConfigs.Where(l => l.IsActive).Select(l => l.LayoutVersion).FirstOrDefault(),
					ProductCount = b.ProdProducts.Count,
					FavoriteCount = b.SupBrandFavorites.Count,
					BannerUrl = b.Img.FileUrl,
					LogoUrl = b.LogoImg.FileUrl,
					SideImageUrl = b.SideImg.FileUrl,
					Audit = new AuditInfoDto
					{
						CreatorId = b.Creator,
						CreatorName = _db.AspNetUsers.Where(u => u.UserNumberId == b.Creator).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
						CreatedDate = b.CreatedDate,
						ReviserId = b.Reviser,
						ReviserName = _db.AspNetUsers.Where(u => u.UserNumberId == b.Reviser).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
						RevisedDate = b.RevisedDate
					}
				})
				.FirstOrDefaultAsync(ct);

		#endregion

		#region 新增、修改、刪除

		public async Task<BrandEditDto?> GetForEditAsync(int id, CancellationToken ct = default)
		{
			var brand = await _db.SupBrands.AsNoTracking().Include(b => b.LogoImg).Include(b => b.SideImg).FirstOrDefaultAsync(b => b.BrandId == id, ct);
			return brand == null ? null : new BrandEditDto
			{
				BrandId = brand.BrandId,
				Version = VersionOf(brand),
				BrandName = brand.BrandName,
				BrandCode = brand.BrandCode,
				SupplierId = brand.SupplierId,
				LogoImgId = brand.LogoImgId,
				LogoUrl = brand.LogoImg?.FileUrl,
				SideImgId = brand.SideImgId,
				SideImageUrl = brand.SideImg?.FileUrl,
				IsFeatured = brand.IsFeatured,
				IsActive = brand.IsActive,
				PublishedCount = await _db.ProdProducts.CountAsync(p => p.BrandId == id && p.IsPublished, ct)
			};
		}

		public async Task SaveAsync(BrandEditDto form, int userId, CancellationToken ct = default)
		{
			var name = form.BrandName.Trim();
			var code = form.BrandCode.Trim();
			var now = TaiwanTime.Now;

			if (form.SupplierId != null && !await _db.SupSuppliers.AnyAsync(s => s.SupplierId == form.SupplierId, ct))
				throw new UserFacingException("找不到這個供應商，請重新選擇", nameof(form.SupplierId));
			await CheckImagesAsync(form, ct);

			try
			{
				if (form.BrandId == 0)
				{
					_db.SupBrands.Add(new SupBrand
					{
						BrandName = name,
						BrandCode = code,
						SupplierId = form.SupplierId,
						LogoImgId = form.LogoImgId,
						SideImgId = form.SideImgId,
						IsFeatured = form.IsFeatured,
						IsActive = form.IsActive,
						Creator = userId,
						CreatedDate = now
					});
					await _db.SaveChangesAsync(ct);
					return;
				}

				// 條件帶上打開表單時的異動時間：中間被別人改過就一筆都不會更新
				var updated = await SameVersion(form.BrandId, form.Version)
					.ExecuteUpdateAsync(set => set
						.SetProperty(b => b.BrandName, name)
						.SetProperty(b => b.BrandCode, code)
						.SetProperty(b => b.SupplierId, form.SupplierId)
						.SetProperty(b => b.LogoImgId, form.LogoImgId)
						.SetProperty(b => b.SideImgId, form.SideImgId)
						.SetProperty(b => b.IsFeatured, form.IsFeatured)
						.SetProperty(b => b.IsActive, form.IsActive)
						.SetProperty(b => b.Reviser, userId)
						.SetProperty(b => b.RevisedDate, now), ct);
				if (updated == 0) throw await NotUpdatedAsync(form.BrandId, ct);
			}
			catch (Exception ex) when (SqlErrors.IsDuplicate(ex))
			{
				throw new UserFacingException($"簡碼「{code}」已經有別的品牌使用", nameof(form.BrandCode));
			}
		}

		/// <summary>只檢查這次換掉的圖片，沒有換的不管它現在的狀態</summary>
		private async Task CheckImagesAsync(BrandEditDto form, CancellationToken ct)
		{
			var current = await _db.SupBrands.Where(b => b.BrandId == form.BrandId).Select(b => new { b.LogoImgId, b.SideImgId }).FirstOrDefaultAsync(ct);
			if (form.LogoImgId is { } logo && logo != current?.LogoImgId && !await _db.SysAssetFiles.IsImageAsync(logo, ct))
				throw new UserFacingException(AssetImages.NotImage, nameof(form.LogoImgId));
			if (form.SideImgId is { } side && side != current?.SideImgId && !await _db.SysAssetFiles.IsImageAsync(side, ct))
				throw new UserFacingException(AssetImages.NotImage, nameof(form.SideImgId));
		}

		public async Task SetActiveAsync(int id, bool isActive, int userId, CancellationToken ct = default)
		{
			var now = TaiwanTime.Now;
			var updated = await _db.SupBrands.Where(b => b.BrandId == id)
				.ExecuteUpdateAsync(set => set
					.SetProperty(b => b.IsActive, isActive)
					.SetProperty(b => b.Reviser, userId)
					.SetProperty(b => b.RevisedDate, now), ct);
			if (updated == 0) throw new UserFacingException(NotFound);
		}

		public async Task SetFeaturedAsync(int id, bool isFeatured, int userId, CancellationToken ct = default)
		{
			var now = TaiwanTime.Now;
			var updated = await _db.SupBrands.Where(b => b.BrandId == id)
				.ExecuteUpdateAsync(set => set
					.SetProperty(b => b.IsFeatured, isFeatured)
					.SetProperty(b => b.Reviser, userId)
					.SetProperty(b => b.RevisedDate, now), ct);
			if (updated == 0) throw new UserFacingException(NotFound);
		}

		public async Task DeleteAsync(int id, CancellationToken ct = default)
		{
			try
			{
				if (await _db.SupBrands.Where(b => b.BrandId == id).ExecuteDeleteAsync(ct) == 0)
					throw new UserFacingException(NotFound);
			}
			catch (Exception ex) when (SqlErrors.IsForeignKey(ex))
			{
				throw new UserFacingException(InUse);
			}
		}

		#endregion

		#region 折扣

		public async Task<BrandDiscountFormDto?> GetDiscountAsync(int id, CancellationToken ct = default)
		{
			var brand = await _db.SupBrands.AsNoTracking().FirstOrDefaultAsync(b => b.BrandId == id, ct);
			if (brand == null) return null;

			var current = DiscountOf(brand);
			var form = new BrandDiscountEditDto { BrandId = id, Version = VersionOf(brand) };
			// 已經結束的折扣不帶進表單，直接填新的一檔
			if (current.State is BrandDiscountState.Running or BrandDiscountState.Upcoming)
			{
				form.Folds = current.Rate * 10;
				form.StartDate = current.StartDate;
				form.EndDate = current.EndDate;
			}
			return new BrandDiscountFormDto(brand.BrandName, brand.IsActive, current, form);
		}

		public async Task SaveDiscountAsync(BrandDiscountEditDto form, int userId, CancellationToken ct = default)
		{
			var brand = await _db.SupBrands.AsNoTracking().FirstOrDefaultAsync(b => b.BrandId == form.BrandId, ct)
				?? throw new UserFacingException(NotFound);

			// 進行中的折扣可以只改折數或結束日；開始日有改才要求不能早於今天
			var today = Today;
			var keepsStart = DiscountOf(brand).State == BrandDiscountState.Running && form.StartDate == brand.StartDate;
			if (form.StartDate < today && !keepsStart)
				throw new UserFacingException("開始日不能早於今天", nameof(form.StartDate));
			if (form.EndDate < today)
				throw new UserFacingException("結束日不能早於今天。要提早結束請按「結束折扣」", nameof(form.EndDate));

			var rate = Math.Round(form.Folds!.Value / 10, 2);
			await UpdateDiscountAsync(form.BrandId, form.Version, rate, form.StartDate, form.EndDate, userId, ct);
		}

		public async Task<string> EndDiscountAsync(int id, int userId, CancellationToken ct = default)
		{
			var brand = await _db.SupBrands.AsNoTracking().FirstOrDefaultAsync(b => b.BrandId == id, ct)
				?? throw new UserFacingException(NotFound);
			var current = DiscountOf(brand);
			if (current.State is BrandDiscountState.None or BrandDiscountState.Ended)
				throw new UserFacingException("這個品牌現在沒有進行中或排定的折扣，請重新整理");

			var yesterday = Today.AddDays(-1);
			if (current.StartDate > yesterday)
			{
				await UpdateDiscountAsync(id, VersionOf(brand), null, null, null, userId, ct);
				return $"「{brand.BrandName}」的折扣已取消";
			}
			await UpdateDiscountAsync(id, VersionOf(brand), current.Rate, current.StartDate, yesterday, userId, ct);
			return $"「{brand.BrandName}」的折扣已結束";
		}

		private async Task UpdateDiscountAsync(int id, long version, decimal? rate, DateOnly? start, DateOnly? end, int userId, CancellationToken ct)
		{
			var now = TaiwanTime.Now;
			var updated = await SameVersion(id, version)
				.ExecuteUpdateAsync(set => set
					.SetProperty(b => b.DiscountRate, rate)
					.SetProperty(b => b.StartDate, start)
					.SetProperty(b => b.EndDate, end)
					.SetProperty(b => b.Reviser, userId)
					.SetProperty(b => b.RevisedDate, now), ct);
			if (updated == 0) throw await NotUpdatedAsync(id, ct);
		}

		private static BrandDiscountInfoDto DiscountOf(SupBrand brand)
			=> new() { Rate = brand.DiscountRate, StartDate = brand.StartDate, EndDate = brand.EndDate };

		#endregion

		private static long VersionOf(SupBrand brand) => (brand.RevisedDate ?? brand.CreatedDate).Ticks;

		private IQueryable<SupBrand> SameVersion(int id, long version)
		{
			var opened = new DateTime(version);
			return _db.SupBrands.Where(b => b.BrandId == id && (b.RevisedDate ?? b.CreatedDate) == opened);
		}

		private async Task<UserFacingException> NotUpdatedAsync(int id, CancellationToken ct)
			=> new(await _db.SupBrands.AnyAsync(b => b.BrandId == id, ct) ? UserFacingException.ChangedByOthers : NotFound);
	}
}
