using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Tests.Common
{
	/// <summary>日期區間的上界</summary>
	public class DatesTests
	{
		[Fact]
		public void 最後一天沒有下一天()
		{
			Assert.Equal(new DateTime(2027, 1, 2), new DateTime(2027, 1, 1, 13, 0, 0).DayAfter());
			Assert.Null(new DateTime(9999, 12, 31).DayAfter());
		}
	}
}
