using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Helpers
{
    // 廣告、活動「現在要不要在前台顯示」的條件。
    // 起訖只填日期（存成當天 00:00），所以開始日 00:00 起顯示，結束日當天整天都還顯示
    public static class MktLiveFilter
    {
        public static IQueryable<MktAd> WhereLive(this IQueryable<MktAd> ads, DateTime now)
        {
            var today = now.Date;
            return ads.Where(a => a.IsActive && a.Status == "aActive"
                && a.StartDate <= now && (a.EndDate == null || a.EndDate >= today));
        }

        public static IQueryable<MktCampaign> WhereLive(this IQueryable<MktCampaign> campaigns, DateTime now)
        {
            var today = now.Date;
            return campaigns.Where(c => c.IsActive
                && c.StartDate <= now && (c.EndDate == null || c.EndDate >= today));
        }
    }
}
