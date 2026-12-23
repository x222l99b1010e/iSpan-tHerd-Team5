using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.MKT
{
	public class CampaignService : ICampaignService
	{
		private readonly tHerdDBContext _db;

		public CampaignService(tHerdDBContext db) => _db = db;

		public Task<List<MKTCampaignDto>> GetActiveAsync()
			=> _db.MktCampaigns.AsNoTracking()
				.WhereLive(TaiwanTime.Now)
				.Select(c => new MKTCampaignDto
				{
					CampaignId = c.CampaignId,
					CampaignName = c.CampaignName,
					CampaignType = c.CampaignType,
					CampaignDescription = c.CampaignDescription,
					ProductType = c.ProductType,
					Status = c.Status,
					StartDate = c.StartDate,
					EndDate = c.EndDate,
					ImgId = c.ImgId,
					IsActive = c.IsActive,
					Creator = c.Creator,
					CreatedDate = c.CreatedDate,
					Reviser = c.Reviser,
					RevisedDate = c.RevisedDate
				})
				.ToListAsync();
	}
}
