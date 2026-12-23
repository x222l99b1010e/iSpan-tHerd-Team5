namespace tHerdBackend.Infra.Helpers
{
	/// <summary>品牌折扣是不是進行中，一律依日期即時判斷；開始日與結束日都含當天</summary>
	public static class BrandDiscount
	{
		public static decimal? RunningRate(decimal? rate, DateOnly? start, DateOnly? end, DateOnly today)
			=> rate is > 0 and < 1 && start <= today && end >= today ? rate : null;
	}
}
