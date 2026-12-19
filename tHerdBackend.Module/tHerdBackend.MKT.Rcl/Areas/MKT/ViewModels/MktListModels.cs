using tHerdBackend.MKT.Rcl.Areas.MKT.Utils;

namespace tHerdBackend.MKT.Rcl.Areas.MKT.ViewModels
{
    public class CouponRow : MktListRow
    {
        public string Code { get; set; } = string.Empty;
        public string Campaign { get; set; } = string.Empty;
        public decimal? Amount { get; set; }
        public decimal? Percent { get; set; }
        public int Left { get; set; }
        public int Total { get; set; }
    }

    public class CampaignRow : MktListRow
    {
        public string? Description { get; set; }
        public int CouponCount { get; set; }
    }

    public class AdRow : MktListRow
    {
        public string Type { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public string? Link { get; set; }
    }

    // _ListCard 部分頁要的標題與表頭
    public record MktListCard(string Title, string[] Headers);
}
