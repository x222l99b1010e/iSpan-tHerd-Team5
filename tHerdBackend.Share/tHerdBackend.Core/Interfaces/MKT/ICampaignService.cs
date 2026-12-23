using tHerdBackend.Core.DTOs.MKT;

namespace tHerdBackend.Core.Interfaces.MKT
{
	public interface ICampaignService
	{
		/// <summary>前台現在要顯示的活動</summary>
		Task<List<MKTCampaignDto>> GetActiveAsync();
	}
}
