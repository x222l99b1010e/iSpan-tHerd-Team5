using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Services.USER;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>改自己的資料時，別的地方先改過就不覆蓋；同一頁連續存好幾次不受影響</summary>
	[Collection(DatabaseCollection.Name)]
	public class ProfileVersionTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 前台的個人資料()
		{
			var number = await _data.MemberAsync(u => u.BirthDate = new DateTime(1990, 1, 1));
			var version = await WithMemberAsync(number, (_, user) => Task.FromResult(ProfileVersion.Of(user)));

			var saved = await SaveMemberAsync(number, version, "先存的");
			await Assert.ThrowsAsync<UserFacingException>(() => SaveMemberAsync(number, version, "後存的"));
			await SaveMemberAsync(number, saved, "再存一次");

			await using var scope = database.NewScope();
			Assert.Equal("再存一次", await scope.Db.AspNetUsers.Where(u => u.UserNumberId == number).Select(u => u.Address).SingleAsync());
		}

		[Fact]
		public async Task 後台的個人資料()
		{
			var number = await _data.MemberAsync();
			var (first, second) = (await MyFormAsync(number), await MyFormAsync(number));
			(first.Address, second.Address) = ("先存的", "後存的");

			first.Version = await SaveMineAsync(number, first);
			await Assert.ThrowsAsync<UserFacingException>(() => SaveMineAsync(number, second));
			first.Address = "再存一次";
			await SaveMineAsync(number, first);

			Assert.Equal("再存一次", (await MyFormAsync(number)).Address);
		}

		private Task<string> SaveMemberAsync(int number, string version, string address)
			=> WithMemberAsync(number, (profiles, user) => profiles.SaveAsync(user, new MemberProfileDto
			{
				LastName = user.LastName,
				FirstName = user.FirstName,
				Gender = user.Gender,
				BirthDate = user.BirthDate,
				Address = address,
				Version = version
			}));

		private async Task<T> WithMemberAsync<T>(int number, Func<MemberProfileService, ApplicationUser, Task<T>> work)
		{
			await using var scope = database.NewScope();
			return await work(scope.Get<MemberProfileService>(), await scope.Get<UserManager<ApplicationUser>>().Users.SingleAsync(u => u.UserNumberId == number));
		}

		private Task<MyProfileDto> MyFormAsync(int number) => AsAsync(number, async account => (await account.GetProfileAsync())!);

		private Task<string> SaveMineAsync(int number, MyProfileDto form) => AsAsync(number, account => account.UpdateProfileAsync(form));

		/// <summary>用這個帳號的身分操作後台的個人資料</summary>
		private async Task<T> AsAsync<T>(int number, Func<IMyAccountService, Task<T>> work)
		{
			await using var scope = database.NewScope();
			scope.Get<SignedInUser>().Id = await scope.Db.AspNetUsers.Where(u => u.UserNumberId == number).Select(u => u.Id).SingleAsync();
			scope.Get<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = scope.Get<IServiceProvider>() };
			return await work(scope.Get<IMyAccountService>());
		}
	}
}
