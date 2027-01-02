using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Infra.Models;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.USER
{
	/// <summary>員工與角色的保護：不能讓後台變成沒有人能管理</summary>
	[Collection(DatabaseCollection.Name)]
	public class StaffAndRoleTests(TestDatabase database) : IAsyncLifetime
	{
		private AspNetRole _staffRole = null!;

		/// <summary>「最後一位超級管理員」要看全部的帳號，所以先停用其他測試留下的</summary>
		public async Task InitializeAsync()
		{
			await using var scope = database.NewScope();
			await scope.Db.AspNetUsers.Where(u => u.Roles.Any(r => r.Name == RoleNames.SuperAdmin)).ExecuteUpdateAsync(set => set.SetProperty(u => u.IsActive, false));
			_staffRole = SeedData.NewRole($"測試員工{Guid.NewGuid():N}");
			scope.Db.AspNetRoles.Add(_staffRole);
			await scope.Db.SaveChangesAsync();
		}

		public Task DisposeAsync() => Task.CompletedTask;

		[Fact]
		public async Task 不能停用自己或移除自己的超級管理員()
		{
			var me = await StaffAsync(RoleNames.SuperAdmin);
			await StaffAsync(RoleNames.SuperAdmin);

			await Assert.ThrowsAsync<UserFacingException>(() => AsAsync(me, s => s.SetActiveAsync(me.Id, false)));
			await Assert.ThrowsAsync<UserFacingException>(() => AsAsync(me, s => s.ChangeRoleAsync(me.Id, _staffRole.Id)));

			Assert.Equal([RoleNames.SuperAdmin], await ActiveRolesAsync(me));
		}

		[Fact]
		public async Task 不能停用最後一位超級管理員或改成別的角色()
		{
			var last = await StaffAsync(RoleNames.SuperAdmin);
			var other = await StaffAsync(_staffRole.Name);

			await Assert.ThrowsAsync<UserFacingException>(() => AsAsync(other, s => s.SetActiveAsync(last.Id, false)));
			await Assert.ThrowsAsync<UserFacingException>(() => AsAsync(other, s => s.ChangeRoleAsync(last.Id, _staffRole.Id)));

			Assert.Equal([RoleNames.SuperAdmin], await ActiveRolesAsync(last));
		}

		[Fact]
		public async Task 兩位超級管理員同時互相停用時會留下一位()
		{
			var first = await StaffAsync(RoleNames.SuperAdmin);
			var second = await StaffAsync(RoleNames.SuperAdmin);

			await Concurrently.RunAsync(database, 2, (scope, i) =>
			{
				var (me, target) = i == 0 ? (first, second) : (second, first);
				scope.Get<SignedInUser>().Id = me.Id;
				return scope.Get<IStaffAdminService>().SetActiveAsync(target.Id, false);
			});

			await using var check = database.NewScope();
			Assert.Equal(1, await check.Db.AspNetUsers.CountAsync(u => u.IsActive && (u.Id == first.Id || u.Id == second.Id)));
		}

		[Fact]
		public async Task 停用員工會讓已經登入的裝置失效()
		{
			var admin = await StaffAsync(RoleNames.SuperAdmin);
			var staff = await StaffAsync(_staffRole.Name);
			await using (var scope = database.NewScope())
				await scope.Get<IRefreshTokenService>().IssueAsync(staff.Id, "jwt", TimeSpan.FromDays(1));

			await AsAsync(admin, s => s.SetActiveAsync(staff.Id, false));

			await using var check = database.NewScope();
			Assert.NotEqual(staff.SecurityStamp, await check.Db.AspNetUsers.Where(u => u.Id == staff.Id).Select(u => u.SecurityStamp).SingleAsync());
			Assert.NotNull((await check.Get<ApplicationDbContext>().RefreshTokens.SingleAsync(t => t.UserId == staff.Id)).RevokedAtUtc);
		}

		[Fact]
		public async Task 不能在員工管理修改會員帳號()
		{
			var admin = await StaffAsync(RoleNames.SuperAdmin);
			var member = await StaffAsync(RoleNames.Member);

			await Assert.ThrowsAsync<UserFacingException>(() => AsAsync(admin, s => s.SetActiveAsync(member.Id, false)));
			await Assert.ThrowsAsync<UserFacingException>(() => AsAsync(admin, s => s.ChangeRoleAsync(member.Id, _staffRole.Id)));

			Assert.Equal([RoleNames.Member], await ActiveRolesAsync(member));
		}

		[Theory]
		[InlineData(RoleNames.SuperAdmin)]
		[InlineData(RoleNames.Member)]
		public async Task 系統角色不能刪除也不能改模組(string name)
		{
			await using var scope = database.NewScope();
			var roles = scope.Get<IRoleAdminService>();
			var id = await scope.Db.AspNetRoles.Where(r => r.Name == name).Select(r => r.Id).SingleAsync();

			await Assert.ThrowsAsync<UserFacingException>(() => roles.DeleteAsync(id));
			await Assert.ThrowsAsync<UserFacingException>(() => roles.SaveModulesAsync(new RoleModulesDto { RoleId = id, Modules = ["ORD"] }));
		}

		[Fact]
		public async Task 建立後的角色只能改描述()
		{
			var superAdmin = await RoleFormAsync(RoleNames.SuperAdmin);
			foreach (var form in new[] { (await RoleFormAsync(_staffRole.Name))!, superAdmin! })
			{
				var name = form.Name;
				(form.Name, form.Description) = ("別的名稱", " 處理訂單 ");
				await UpdateRoleAsync(form);

				Assert.Equal("處理訂單", (await RoleFormAsync(name!))!.Description);
			}
			Assert.Null(await RoleFormAsync("別的名稱"));
		}

		[Fact]
		public async Task 別人先改過角色時要重新打開再改()
		{
			var (first, second) = (await RoleFormAsync(_staffRole.Name), await RoleFormAsync(_staffRole.Name));
			(first!.Description, second!.Description) = ("先存的", "後存的");
			await UpdateRoleAsync(first);

			await Assert.ThrowsAsync<UserFacingException>(() => UpdateRoleAsync(second));

			Assert.Equal("先存的", (await RoleFormAsync(_staffRole.Name))!.Description);
		}

		[Fact]
		public async Task 別人先改過模組時要重新打開再改()
		{
			await using var scope = database.NewScope();
			var roles = scope.Get<IRoleAdminService>();
			var (first, second) = ((await roles.GetModulesAsync(_staffRole.Id))!, (await roles.GetModulesAsync(_staffRole.Id))!);
			(first.Modules, second.Modules) = (["ORD"], ["CS"]);
			await roles.SaveModulesAsync(first);

			await Assert.ThrowsAsync<UserFacingException>(() => roles.SaveModulesAsync(second));

			Assert.Equal(["ORD"], (await roles.GetModulesAsync(_staffRole.Id))!.Modules);
		}

		[Fact]
		public async Task 兩個人同時勾選同一個模組只存一份()
		{
			await using var scope = database.NewScope();
			var form = (await scope.Get<IRoleAdminService>().GetModulesAsync(_staffRole.Id))!;
			form.Modules = ["ORD"];

			var saved = await Concurrently.RunAsync(database, 4, (s, _) => s.Get<IRoleAdminService>().SaveModulesAsync(form));

			Assert.Equal(1, saved);
			Assert.Equal(1, await scope.Db.UserRoleModules.CountAsync(m => m.AdminRoleId == _staffRole.Id));
		}

		[Fact]
		public async Task 換了電子郵件就解除綁定過的Google登入()
		{
			var admin = await StaffAsync(RoleNames.SuperAdmin);
			var (moved, same) = (await StaffAsync(_staffRole.Name), await StaffAsync(_staffRole.Name));
			foreach (var user in new[] { moved, same })
			{
				await using var scope = database.NewScope();
				var users = scope.Get<UserManager<ApplicationUser>>();
				Assert.True((await users.AddLoginAsync((await users.FindByIdAsync(user.Id))!, new UserLoginInfo("Google", user.Id, "Google"))).Succeeded);
			}

			await AsAsync(admin, s => s.UpdateFieldAsync(moved.Id, nameof(AccountProfileDto.Email), $"new{Guid.NewGuid():N}@example.com"));
			await AsAsync(admin, s => s.UpdateFieldAsync(same.Id, nameof(AccountProfileDto.LastName), "新姓"));

			await using var check = database.NewScope();
			Assert.Null(await check.Get<UserManager<ApplicationUser>>().FindByLoginAsync("Google", moved.Id));
			Assert.NotNull(await check.Get<UserManager<ApplicationUser>>().FindByLoginAsync("Google", same.Id));
		}

		[Fact]
		public async Task 會員角色不在角色管理裡()
		{
			Assert.Null(await RoleFormAsync(RoleNames.Member));

			await using var scope = database.NewScope();
			var member = await scope.Db.AspNetRoles.SingleAsync(r => r.Name == RoleNames.Member);
			await Assert.ThrowsAsync<UserFacingException>(() => UpdateRoleAsync(new RoleEditDto { Id = member.Id, Version = member.ConcurrencyStamp, Name = member.Name }));
		}

		[Fact]
		public async Task 還有員工使用的角色不能刪除()
		{
			await StaffAsync(_staffRole.Name);
			await using var scope = database.NewScope();

			await Assert.ThrowsAsync<UserFacingException>(() => scope.Get<IRoleAdminService>().DeleteAsync(_staffRole.Id));

			Assert.True(await scope.Db.AspNetRoles.AnyAsync(r => r.Id == _staffRole.Id));
		}

		/// <summary>打開角色的編輯視窗；找不到或不能編輯時是 null</summary>
		private async Task<RoleEditDto?> RoleFormAsync(string name)
		{
			await using var scope = database.NewScope();
			var id = await scope.Db.AspNetRoles.Where(r => r.Name == name).Select(r => r.Id).SingleOrDefaultAsync();
			return id == null ? null : await scope.Get<IRoleAdminService>().GetFormAsync(id);
		}

		private async Task UpdateRoleAsync(RoleEditDto form)
		{
			await using var scope = database.NewScope();
			await scope.Get<IRoleAdminService>().UpdateDescriptionAsync(form);
		}

		private async Task<ApplicationUser> StaffAsync(string role)
		{
			await using var scope = database.NewScope();
			var users = scope.Get<UserManager<ApplicationUser>>();
			var email = $"staff{Guid.NewGuid():N}@example.com";
			var user = new ApplicationUser { UserName = email, Email = email, LastName = "測試", FirstName = "員工", Gender = "女" };
			Assert.True((await users.CreateAsync(user)).Succeeded);
			Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
			return user;
		}

		/// <summary>用某位員工的身分操作員工管理</summary>
		private async Task AsAsync(ApplicationUser me, Func<IStaffAdminService, Task> work)
		{
			await using var scope = database.NewScope();
			scope.Get<SignedInUser>().Id = me.Id;
			await work(scope.Get<IStaffAdminService>());
		}

		/// <summary>帳號啟用中的角色；停用時是空的</summary>
		private async Task<List<string>> ActiveRolesAsync(ApplicationUser user)
		{
			await using var scope = database.NewScope();
			return await scope.Db.AspNetUsers.Where(u => u.Id == user.Id && u.IsActive).SelectMany(u => u.Roles).Select(r => r.Name).ToListAsync();
		}
	}
}
