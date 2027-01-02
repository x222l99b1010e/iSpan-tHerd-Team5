using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Services.USER;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>後台新增與修改帳號的個人資料</summary>
	[Collection(DatabaseCollection.Name)]
	public class AccountEditTests(TestDatabase database)
	{
		private readonly TestData _data = new(database);

		[Fact]
		public async Task 後台新增的會員有推薦碼()
		{
			var email = $"added{Guid.NewGuid():N}@example.com";
			await using var scope = database.NewScope();

			await scope.Get<IMemberAdminService>().CreateAsync(new MemberEditDto { LastName = "測試", FirstName = "新增", Email = email });

			Assert.StartsWith("REF-", await scope.Db.AspNetUsers.Where(u => u.Email == email).Select(u => u.ReferralCode).SingleAsync());
		}

		[Fact]
		public async Task 原本沒有姓的會員可以維持空白()
		{
			var member = await _data.MemberAsync(m => m.LastName = "");
			await using var scope = database.NewScope();
			var id = await scope.Db.AspNetUsers.Where(u => u.UserNumberId == member).Select(u => u.Id).SingleAsync();
			var members = scope.Get<IMemberAdminService>();
			var form = (await members.GetFormAsync(id))!;
			form.Address = "測試路 1 號";

			await members.UpdateAsync(form);

			Assert.Equal("測試路 1 號", await scope.Db.AspNetUsers.Where(u => u.Id == id).Select(u => u.Address).SingleAsync());
		}

		[Fact]
		public async Task 原本有姓的會員和新增的帳號不能空白()
		{
			var member = await _data.MemberAsync();
			await using var scope = database.NewScope();
			var id = await scope.Db.AspNetUsers.Where(u => u.UserNumberId == member).Select(u => u.Id).SingleAsync();
			var members = scope.Get<IMemberAdminService>();
			var form = (await members.GetFormAsync(id))!;
			form.LastName = "";

			await Assert.ThrowsAsync<UserFacingException>(() => members.UpdateAsync(form));
			await Assert.ThrowsAsync<UserFacingException>(() => members.CreateAsync(
				new MemberEditDto { FirstName = "新增", Email = $"added{Guid.NewGuid():N}@example.com" }));
		}

		[Theory]
		[InlineData("abcde fghjk", "ABCDE-FGHJK")]
		[InlineData("ABCDEFGHJK", "ABCDE-FGHJK")]
		[InlineData(" ABCDE-FGHJK ", "ABCDE-FGHJK")]
		public void 復原碼有沒有打空格或橫線都可以(string typed, string code)
			=> Assert.Equal(code, TwoFactorService.AsRecoveryCode(typed));
	}
}
