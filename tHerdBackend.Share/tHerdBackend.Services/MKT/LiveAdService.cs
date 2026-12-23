using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.MKT
{
	/// <summary>現在要在前台顯示的廣告</summary>
	public class LiveAdService
	{
		private readonly tHerdDBContext _db;

		public LiveAdService(tHerdDBContext db) => _db = db;

		/// <param name="type">AdTypes 的其中一種；沒有這一種時是空的</param>
		public Task<List<LiveAdDto>> ListAsync(string? type, CancellationToken ct = default)
			=> Query(type).OrderBy(a => a.AdId).Select(ToDto).ToListAsync(ct);

		/// <summary>最新的一則輪播，沒有時是 null</summary>
		public Task<LiveAdDto?> LatestAsync(CancellationToken ct = default)
			=> Query(AdTypes.Carousel).OrderByDescending(a => a.StartDate).ThenByDescending(a => a.AdId).Select(ToDto).FirstOrDefaultAsync(ct);

		private IQueryable<MktAd> Query(string? type) => _db.MktAds.AsNoTracking().WhereLive(TaiwanTime.Now).Where(a => a.AdType == type);

		private static readonly Expression<Func<MktAd, LiveAdDto>> ToDto = a => new LiveAdDto
		{
			Id = a.AdId,
			Title = a.Title,
			Description = a.Content,
			ButtonText = a.ButtonText,
			ImageUrl = a.Img != null && a.Img.IsActive && !a.Img.IsDeleted ? a.Img.FileUrl : null,
			Link = a.ButtonLink
		};
	}
}
