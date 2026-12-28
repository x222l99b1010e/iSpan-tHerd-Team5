using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Tests.USER
{
	public class UserProfileRulesTests
	{
		[Theory]
		[InlineData("0912-345-678", true)]
		[InlineData("(02) 2345-6789 #12", true)]
		[InlineData("+886 912 345 678", true)]
		[InlineData("-", false)]
		[InlineData("1234567", false)]
		[InlineData("0912345678 王", false)]
		public void 電話至少要有八個數字(string phone, bool isValid) => Assert.Equal(isValid, UserProfileRules.CheckPhone(phone) == null);
	}
}
