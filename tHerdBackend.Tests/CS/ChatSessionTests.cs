using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Services.CS;
using tHerdBackend.Tests.Support;

namespace tHerdBackend.Tests.CS
{
	/// <summary>即時客服：一段對話由一位客服處理</summary>
	[Collection(DatabaseCollection.Name)]
	public class ChatSessionTests(TestDatabase database) : IAsyncLifetime
	{
		private readonly TestData _data = new(database);
		private int _amy;
		private int _ben;

		public async Task InitializeAsync()
		{
			_amy = await StaffAsync("艾米");
			_ben = await StaffAsync("班恩");
		}

		public Task DisposeAsync() => Task.CompletedTask;

		[Fact]
		public async Task 回覆還沒有人接的對話就由自己處理()
		{
			var room = await AskAsync();
			Assert.Null(room.StaffId);
			Assert.Equal(1, room.WaitingCount);

			await ReplyAsync(room, _amy, "您好");

			var replied = await RoomAsync(room);
			Assert.Equal((_amy, "艾米", 0), (replied.StaffId, replied.StaffName, replied.WaitingCount));
			// 自己處理中的，畫面還沒更新時照樣可以再回
			await ReplyAsync(room, _amy, "還有什麼可以幫您");
		}

		[Fact]
		public async Task 角色不能再用客服模組就不能待在聊天室()
		{
			var role = await _data.RoleAsync("CS", "ORD");
			var (agent, member) = (await AccountAsync(role), await AccountAsync(RoleNames.Member));
			var admin = await AccountAsync(RoleNames.SuperAdmin);
			Assert.Equal(new HashSet<string> { agent, admin }, await WithAccessAsync(agent, member, admin));

			await using (var scope = database.NewScope())
				await _data.SetModulesAsync(await scope.Db.AspNetRoles.Where(r => r.Name == role).Select(r => r.Id).SingleAsync(), "ORD");

			Assert.Equal(new HashSet<string> { admin }, await WithAccessAsync(agent, member, admin));
		}

		/// <summary>有這個角色的帳號</summary>
		private async Task<string> AccountAsync(string role)
		{
			var number = await _data.MemberAsync();
			await using var scope = database.NewScope();
			var user = await scope.Db.AspNetUsers.Include(u => u.Roles).SingleAsync(u => u.UserNumberId == number);
			user.Roles = [await scope.Db.AspNetRoles.SingleAsync(r => r.Name == role)];
			await scope.Db.SaveChangesAsync();
			return user.Id;
		}

		private async Task<HashSet<string>> WithAccessAsync(params string[] userIds)
		{
			await using var scope = database.NewScope();
			return await scope.Get<ChatSessionService>().StaffWithAccessAsync(userIds);
		}

		[Fact]
		public async Task 兩位客服同時接只有一位接到()
		{
			var room = await AskAsync();
			int[] staff = [_amy, _ben];

			var taken = await Concurrently.RunAsync(database, 2, (scope, i) => scope.Get<ChatSessionService>().TakeAsync(room.SessionId, staff[i], null));

			Assert.Equal(1, taken);
			Assert.Contains((await RoomAsync(room)).StaffId!.Value, staff);
		}

		[Fact]
		public async Task 兩位客服同時回覆只有一位送出()
		{
			var room = await AskAsync();
			int[] staff = [_amy, _ben];

			var sent = await Concurrently.RunAsync(database, 2, (scope, i) => scope.Get<ChatSessionService>().AddFromStaffAsync(room.SessionId, staff[i], null, "您好"));

			Assert.Equal(1, sent);
			var reply = Assert.Single(await MessagesAsync(room), m => m.IsStaff);
			Assert.Equal((await RoomAsync(room)).StaffName, reply.StaffName);
		}

		[Fact]
		public async Task 別人接走之後要看過最新的處理人才能接手()
		{
			var room = await AskAsync();
			await TakeAsync(room, _amy);

			var error = await Assert.ThrowsAsync<UserFacingException>(() => ReplyAsync(room, _ben, "搶著回"));
			Assert.Contains("剛由艾米接手", error.Message);
			Assert.DoesNotContain(await MessagesAsync(room), m => m.IsStaff);

			await ReplyAsync(await RoomAsync(room), _ben, "換我處理");
			Assert.Equal(_ben, (await RoomAsync(room)).StaffId);
		}

		[Fact]
		public async Task 換人處理後每一句還是記著原本回的人()
		{
			var room = await AskAsync();
			await ReplyAsync(room, _amy, "第一句");
			await ReplyAsync(await RoomAsync(room), _ben, "第二句");

			Assert.Equal([(null, "請問什麼時候出貨"), ("艾米", "第一句"), ("班恩", "第二句")], (await MessagesAsync(room)).Select(m => (m.StaffName, m.Text)));
		}

		[Fact]
		public async Task 已經刪除的對話不能接()
		{
			var gone = new ChatRoomDto { SessionId = int.MaxValue };

			var error = await Assert.ThrowsAsync<UserFacingException>(() => TakeAsync(gone, _amy));

			Assert.Contains("已經不在了", error.Message);
		}

		[Fact]
		public async Task 客人與客服同時說話每一句都存得進去()
		{
			var room = await AskAsync();
			await TakeAsync(room, _amy);
			const int Count = 40;

			// 每說一句，客服的畫面就會重讀一次對話
			await Concurrently.RunAsync(database, Count, async (scope, i) =>
			{
				var chat = scope.Get<ChatSessionService>();
				if (i % 2 == 0) await chat.AddFromCustomerAsync(room.SessionId, null, "請問");
				else await chat.AddFromStaffAsync(room.SessionId, _amy, _amy, "您好");
				await chat.GetRoomAsync(room.SessionId);
			});

			Assert.Equal(Count + 1, (await MessagesAsync(room)).Count);
		}

		private Task<int> StaffAsync(string name) => _data.MemberAsync(user => (user.LastName, user.FirstName) = (name[..1], name[1..]));

		/// <summary>一位訪客說了第一句話，回傳客服畫面上看到的對話</summary>
		private async Task<ChatRoomDto> AskAsync()
		{
			await using var scope = database.NewScope();
			var chat = scope.Get<ChatSessionService>();
			var (id, _) = await chat.AddFromCustomerAsync(null, null, "請問什麼時候出貨");
			return await chat.GetRoomAsync(id);
		}

		/// <summary>照著畫面上看到的處理人接手</summary>
		private async Task TakeAsync(ChatRoomDto seen, int staff)
		{
			await using var scope = database.NewScope();
			await scope.Get<ChatSessionService>().TakeAsync(seen.SessionId, staff, seen.StaffId);
		}

		private async Task ReplyAsync(ChatRoomDto seen, int staff, string text)
		{
			await using var scope = database.NewScope();
			await scope.Get<ChatSessionService>().AddFromStaffAsync(seen.SessionId, staff, seen.StaffId, text);
		}

		private async Task<ChatRoomDto> RoomAsync(ChatRoomDto room)
		{
			await using var scope = database.NewScope();
			return await scope.Get<ChatSessionService>().GetRoomAsync(room.SessionId);
		}

		private async Task<List<ChatStaffMessageDto>> MessagesAsync(ChatRoomDto room)
		{
			await using var scope = database.NewScope();
			return await scope.Get<ChatSessionService>().GetMessagesAsync(room.SessionId);
		}
	}
}
