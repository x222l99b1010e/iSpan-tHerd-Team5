using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.SUP.Brand;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.SUP
{
	/// <summary>前台的品牌頁與會員收藏的品牌</summary>
	public class BrandPageService
	{
		private readonly IBrandCatalogRepository _brands;
		private readonly IBrandLayoutService _layouts;
		private readonly tHerdDBContext _db;

		public BrandPageService(IBrandCatalogRepository brands, IBrandLayoutService layouts, tHerdDBContext db)
		{
			_brands = brands;
			_layouts = layouts;
			_db = db;
		}

		/// <summary>找不到或已停用時是 null</summary>
		public async Task<BrandPageDto?> GetAsync(int brandId, CancellationToken ct = default)
		{
			var page = await _brands.GetPageAsync(brandId, ct);
			if (page == null) return null;

			var layout = await _layouts.GetPublishedAsync(brandId, ct);
			page.BannerLinkUrl = layout.BannerLinkUrl;
			page.Blocks = layout.Blocks;
			page.Highlights = layout.Highlights;
			return page;
		}

		public Task<List<int>> GetFavoriteIdsAsync(int userNumberId, CancellationToken ct = default)
			=> _db.SupBrandFavorites.Where(f => f.UserNumberId == userNumberId).Select(f => f.BrandId).ToListAsync(ct);

		/// <summary>停用的品牌不能再收藏，但已經收藏的可以取消</summary>
		public async Task SetFavoriteAsync(int brandId, int userNumberId, bool on, CancellationToken ct = default)
		{
			var mine = _db.SupBrandFavorites.Where(f => f.BrandId == brandId && f.UserNumberId == userNumberId);
			if (!on)
			{
				await mine.ExecuteDeleteAsync(ct);
				return;
			}
			if (await mine.AnyAsync(ct)) return;
			if (!await _db.SupBrands.AnyAsync(b => b.BrandId == brandId && b.IsActive, ct)) throw new UserFacingException("找不到這個品牌，可能已經停用");

			_db.SupBrandFavorites.Add(new SupBrandFavorite { BrandId = brandId, UserNumberId = userNumberId, CreatedDate = TaiwanTime.Now });
			try
			{
				await _db.SaveChangesAsync(ct);
			}
			catch (DbUpdateException ex) when (SqlErrors.IsDuplicate(ex))
			{
				// 同一個人同時送出兩次，另一個請求已經加好
				_db.ChangeTracker.Clear();
			}
		}
	}
}
