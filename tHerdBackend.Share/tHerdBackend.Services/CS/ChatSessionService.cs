using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.CS
{
	/// <summary>
	/// 即時客服的對話紀錄。會員固定同一段對話；訪客一次一段，第一句話送出時才建立。
	/// 一段對話由一位客服處理：按了接手或回覆的人就是。每句回覆都記下是誰回的
	/// </summary>
	public class ChatSessionService
	{
		private const int MaxMessages = 200;
		private const string SessionGone = "這段對話已經不在了，請重新整理";

		private readonly tHerdDBContext _db;

		public ChatSessionService(tHerdDBContext db) => _db = db;

		/// <summary>這些帳號裡現在能用客服模組的（後台「系統權限管理」勾選的，或超級管理員）</summary>
		public Task<HashSet<string>> StaffWithAccessAsync(IReadOnlyCollection<string> userIds, CancellationToken ct = default)
			=> _db.AspNetUsers.AsNoTracking()
				.Where(u => userIds.Contains(u.Id) && u.Roles.Any(r => r.Name == RoleNames.SuperAdmin || r.UserRoleModules.Any(m => m.ModuleId == ChatCodes.ModuleId)))
				.Select(u => u.Id)
				.ToHashSetAsync(ct);

		private IQueryable<CsChatSession> Sessions => _db.CsChatSessions.Where(s => s.Status == ChatCodes.StatusLive);

		public Task<int?> FindByMemberAsync(int userId, CancellationToken ct = default)
			=> Sessions.Where(s => s.UserId == userId).OrderByDescending(s => s.SessionId).Select(s => (int?)s.SessionId).FirstOrDefaultAsync(ct);

		/// <summary>訪客的對話還在不在（保留期限過了會刪除）</summary>
		public Task<bool> IsGuestSessionAsync(int sessionId, CancellationToken ct = default)
			=> Sessions.AnyAsync(s => s.SessionId == sessionId && s.UserId == null, ct);

		/// <summary>最近的訊息，舊的在前面</summary>
		public async Task<List<ChatStaffMessageDto>> GetMessagesAsync(int sessionId, CancellationToken ct = default)
		{
			var messages = await _db.CsChatMessages.AsNoTracking()
				.Where(m => m.SessionId == sessionId && m.Session.Status == ChatCodes.StatusLive)
				.OrderByDescending(m => m.MessageId).Take(MaxMessages)
				.Select(m => new ChatStaffMessageDto(m.MessageId, m.SenderType == ChatCodes.SenderStaff,
					_db.AspNetUsers.Where(u => u.UserNumberId == m.StaffId).Select(u => u.LastName + u.FirstName).FirstOrDefault(), m.Message, m.CreatedDate))
				.ToListAsync(ct);
			messages.Reverse();
			return messages;
		}

		/// <summary>客人說一句話；還沒有對話就建立一段。回傳是哪一段對話</summary>
		public async Task<(int SessionId, ChatStaffMessageDto Message)> AddFromCustomerAsync(int? sessionId, int? userId, string text, CancellationToken ct = default)
			=> await _db.InTransactionAsync(async () =>
			{
				if (sessionId == null && userId is { } member)
				{
					// 會員同時開兩個分頁說第一句話時，只能建立一段
					await _db.Database.ExecuteSqlAsync($"SELECT SessionId FROM CS_ChatSession WITH (UPDLOCK, HOLDLOCK) WHERE UserId = {member}", ct);
					sessionId = await FindByMemberAsync(member, ct);
				}
				if (sessionId is not { } id || !await TouchAsync(id, ct))
				{
					var now = TaiwanTime.Now;
					var session = new CsChatSession { UserId = userId, Channel = ChatCodes.ChannelWeb, Status = ChatCodes.StatusLive, CreatedDate = now, RevisedDate = now };
					_db.CsChatSessions.Add(session);
					await _db.SaveChangesAsync(ct);
					id = session.SessionId;
				}
				return (id, await AddAsync(id, null, text, ct));
			}, ct);

		/// <summary>
		/// 接手一段對話。fromStaffId 是畫面上看到的處理人（還沒有人接是 null）；
		/// 按下去之前已經換成別人時不會搶過來，請對方看過再決定
		/// </summary>
		public async Task TakeAsync(int sessionId, int staffId, int? fromStaffId, CancellationToken ct = default)
		{
			var session = Sessions.Where(s => s.SessionId == sessionId);
			var taken = await session.Where(s => s.StaffId == staffId || s.StaffId == fromStaffId).ExecuteUpdateAsync(set => set.SetProperty(s => s.StaffId, staffId), ct);
			if (taken > 0) return;

			if (!await session.AnyAsync(ct)) throw new UserFacingException(SessionGone);
			throw new UserFacingException($"這段對話剛由{(await GetRoomAsync(sessionId, ct)).StaffName}接手，請再確認一次");
		}

		/// <summary>客服回一句話，同時接手這段對話。回傳這段對話是哪個會員，訪客是 null</summary>
		public Task<(int? UserId, ChatStaffMessageDto Message)> AddFromStaffAsync(int sessionId, int staffId, int? fromStaffId, string text, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				await TakeAsync(sessionId, staffId, fromStaffId, ct);
				await TouchAsync(sessionId, ct);
				var userId = await Sessions.Where(s => s.SessionId == sessionId).Select(s => s.UserId).SingleAsync(ct);
				return (userId, await AddAsync(sessionId, staffId, text, ct));
			}, ct);

		/// <summary>
		/// 更新對話最後說話的時間，回傳對話還在不在。要在存訊息之前做：
		/// 客服的畫面也是先讀對話再讀訊息，順序相反時兩邊會互相卡住，其中一邊失敗
		/// </summary>
		private async Task<bool> TouchAsync(int sessionId, CancellationToken ct)
		{
			var now = TaiwanTime.Now;
			return await Sessions.Where(s => s.SessionId == sessionId).ExecuteUpdateAsync(set => set.SetProperty(s => s.RevisedDate, now), ct) > 0;
		}

		/// <summary>staffId 是 null 代表客人說的</summary>
		private async Task<ChatStaffMessageDto> AddAsync(int sessionId, int? staffId, string text, CancellationToken ct)
		{
			var isStaff = staffId != null;
			var message = new CsChatMessage
			{
				SessionId = sessionId,
				SenderType = isStaff ? ChatCodes.SenderStaff : ChatCodes.SenderCustomer,
				StaffId = staffId,
				Message = text,
				CreatedDate = TaiwanTime.Now
			};
			_db.CsChatMessages.Add(message);
			await _db.SaveChangesAsync(ct);
			var staffName = isStaff ? await _db.AspNetUsers.Where(u => u.UserNumberId == staffId).Select(u => u.LastName + u.FirstName).FirstOrDefaultAsync(ct) : null;
			return new ChatStaffMessageDto(message.MessageId, isStaff, staffName, text, message.CreatedDate);
		}

		/// <summary>最近有說話的對話，最新的在前面</summary>
		public Task<List<ChatRoomDto>> GetRoomsAsync(CancellationToken ct = default)
			=> RoomsAsync(Sessions.OrderByDescending(s => s.RevisedDate).ThenByDescending(s => s.SessionId).Take(ChatCodes.MaxRooms), ct);

		public async Task<ChatRoomDto> GetRoomAsync(int sessionId, CancellationToken ct = default)
			=> (await RoomsAsync(Sessions.Where(s => s.SessionId == sessionId), ct)).Single();

		private async Task<List<ChatRoomDto>> RoomsAsync(IQueryable<CsChatSession> sessions, CancellationToken ct)
		{
			var rows = await sessions.AsNoTracking()
				.Select(s => new
				{
					s.SessionId,
					s.UserId,
					Name = _db.AspNetUsers.Where(u => u.UserNumberId == s.UserId).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
					Waiting = s.CsChatMessages.Count(m => m.SenderType == ChatCodes.SenderCustomer
						&& m.MessageId > (s.CsChatMessages.Where(x => x.SenderType == ChatCodes.SenderStaff).Max(x => (int?)x.MessageId) ?? 0)),
					LastMessage = s.CsChatMessages.OrderByDescending(m => m.MessageId).Select(m => m.Message).FirstOrDefault(),
					LastTime = s.RevisedDate ?? s.CreatedDate,
					s.StaffId,
					StaffName = _db.AspNetUsers.Where(u => u.UserNumberId == s.StaffId).Select(u => u.LastName + u.FirstName).FirstOrDefault()
				})
				.ToListAsync(ct);
			return rows.ConvertAll(s => new ChatRoomDto
			{
				SessionId = s.SessionId,
				UserId = s.UserId,
				Name = s.UserId is not { } userId ? $"訪客 {s.SessionId}" : string.IsNullOrWhiteSpace(s.Name) ? $"會員 {userId}" : s.Name,
				WaitingCount = s.Waiting,
				LastMessage = s.LastMessage,
				LastTime = s.LastTime,
				StaffId = s.StaffId,
				StaffName = s.StaffName
			});
		}

		/// <summary>刪掉過了保留期限的訊息，以及因此變空的對話。回傳刪了幾則訊息</summary>
		public Task<int> DeleteBeforeAsync(DateTime time, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var count = await _db.CsChatMessages.Where(m => m.Session.Status == ChatCodes.StatusLive && m.CreatedDate < time).ExecuteDeleteAsync(ct);
				await Sessions.Where(s => (s.RevisedDate ?? s.CreatedDate) < time && !s.CsChatMessages.Any()).ExecuteDeleteAsync(ct);
				return count;
			}, ct);
	}
}
