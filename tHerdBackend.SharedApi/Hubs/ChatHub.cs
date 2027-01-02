using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.RateLimiting;
using tHerdBackend.Core.DTOs.CS;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.ValueObjects;
using tHerdBackend.Services.Common.Auth;
using tHerdBackend.Services.CS;

namespace tHerdBackend.SharedApi.Hubs
{
	public interface IChatClient
	{
		/// <summary>給客人：同一段對話有新訊息</summary>
		Task ReceiveMessage(ChatMessageDto message);

		/// <summary>給客人：有沒有客服在線上</summary>
		Task StaffOnlineChanged(bool isOnline);

		/// <summary>給客服：某段對話有新訊息，或是換人處理（沒有訊息）</summary>
		Task RoomChanged(ChatRoomDto room, ChatStaffMessageDto? message);

		/// <summary>給客服：客人上線或離線</summary>
		Task RoomOnlineChanged(int sessionId, bool isOnline);

		/// <summary>給客服：某位客服上線或離線</summary>
		Task ColleagueOnlineChanged(int staffId, bool isOnline);
	}

	/// <summary>
	/// 即時客服。連線後先呼叫 Open（客人）或 OpenStaff（客服），決定這個連線的身分。
	/// 會員看登入憑證；訪客第一次說話後拿到一張憑證，重新整理時帶回來就能接著說。
	/// 訊息是純文字，都會存進資料庫
	/// </summary>
	public class ChatHub : Hub<IChatClient>
	{
		private const string StaffGroup = "staff";
		private const string CustomerGroup = "customers";
		private const string StateKey = "chat";
		private const int MessagesPerMinute = 20;

		// 登入的會員各算各的，訪客依連線來源算
		private static readonly PartitionedRateLimiter<string> SendLimit = PartitionedRateLimiter.Create<string, string>(key =>
			RateLimitPartition.GetSlidingWindowLimiter(key, _ => new SlidingWindowRateLimiterOptions
			{
				PermitLimit = MessagesPerMinute,
				Window = TimeSpan.FromMinutes(1),
				SegmentsPerWindow = 6
			}));

		private sealed class Connection
		{
			/// <summary>客服的員工編號；客人是 null</summary>
			public int? StaffId { get; init; }
			public int? UserId { get; init; }
			public int? SessionId { get; set; }

			/// <summary>這位客人所有分頁共用的代號；訪客還沒說話時沒有</summary>
			public string? Customer => StaffId != null ? null : CustomerKey(UserId, SessionId);
		}

		private readonly ChatSessionService _sessions;
		private readonly ChatPresence _presence;
		private readonly IDataProtector _tickets;
		private readonly ILogger<ChatHub> _logger;

		public ChatHub(ChatSessionService sessions, ChatPresence presence, IDataProtectionProvider protection, ILogger<ChatHub> logger)
		{
			_sessions = sessions;
			_presence = presence;
			_tickets = protection.CreateProtector("CustomerChat.GuestSession");
			_logger = logger;
		}

		private static string? CustomerKey(int? userId, int? sessionId) => userId != null ? $"member-{userId}" : sessionId != null ? $"guest-{sessionId}" : null;

		private Connection? State => Context.Items.TryGetValue(StateKey, out var state) ? (Connection?)state : null;

		private bool IsFromStaffPage => Context.User?.HasClaim(c => c.Type == ChatCodes.StaffClaim) == true;

		private int? CurrentUserId => int.TryParse(Context.User?.FindFirstValue(JwtTokenService.UserNumberIdClaim), out var id) && id > 0 ? id : null;

		#region 客人

		/// <summary>打開聊天室，拿到之前的對話</summary>
		public Task<ApiResponse<ChatOpenedDto>> Open(string? ticket) => RunAsync(async () =>
		{
			if (State != null) throw new UserFacingException("聊天室已經開了");

			var userId = CurrentUserId;
			var sessionId = userId is { } member ? await _sessions.FindByMemberAsync(member, Context.ConnectionAborted) : await ReadTicketAsync(ticket);
			var state = new Connection { UserId = userId, SessionId = sessionId };
			Context.Items[StateKey] = state;

			await Groups.AddToGroupAsync(Context.ConnectionId, CustomerGroup);
			await JoinAsync(state);
			var messages = sessionId is { } id ? await _sessions.GetMessagesAsync(id, Context.ConnectionAborted) : [];
			return new ChatOpenedDto(_presence.Staff.Any, messages.ConvertAll(m => m.ForCustomer()));
		});

		public Task<ApiResponse<ChatSentDto>> Send(string? text) => RunAsync(async () =>
		{
			if (State is not { StaffId: null } state) throw new UserFacingException("聊天室還沒準備好，請重新整理");
			var message = CheckText(text);
			var source = state.UserId is { } member ? $"member-{member}" : Context.GetHttpContext()?.Connection.RemoteIpAddress?.ToString() ?? "";
			using var lease = SendLimit.AttemptAcquire(source);
			if (!lease.IsAcquired) throw new UserFacingException("訊息送得太快了，請一分鐘後再試");

			// 客人可能一送出就關掉頁面，已經收到的訊息還是要存
			var (sessionId, saved) = await _sessions.AddFromCustomerAsync(state.SessionId, state.UserId, message, CancellationToken.None);
			var isNewCustomer = state.Customer == null;
			state.SessionId = sessionId;
			if (isNewCustomer) await JoinAsync(state);

			await Clients.OthersInGroup(state.Customer!).ReceiveMessage(saved.ForCustomer());
			await Clients.Group(StaffGroup).RoomChanged(await GetRoomAsync(sessionId), saved);
			return new ChatSentDto(saved.ForCustomer(), state.UserId == null ? _tickets.Protect(sessionId.ToString()) : null);
		});

		private async Task JoinAsync(Connection state)
		{
			if (state.Customer is not { } customer) return;
			await Groups.AddToGroupAsync(Context.ConnectionId, customer);
			if (_presence.Customers.Add(customer) && state.SessionId is { } sessionId) await Clients.Group(StaffGroup).RoomOnlineChanged(sessionId, true);
		}

		private async Task<int?> ReadTicketAsync(string? ticket)
		{
			if (string.IsNullOrEmpty(ticket)) return null;
			try
			{
				var sessionId = int.Parse(_tickets.Unprotect(ticket));
				return await _sessions.IsGuestSessionAsync(sessionId, Context.ConnectionAborted) ? sessionId : null;
			}
			catch (CryptographicException)
			{
				// 改過的，或金鑰已經換掉的憑證：當成新的訪客
				return null;
			}
		}

		#endregion

		#region 客服

		/// <summary>進入客服模式，拿到最近的對話</summary>
		public Task<ApiResponse<ChatStaffOpenedDto>> OpenStaff() => RunAsync(async () =>
		{
			if (State != null) throw new UserFacingException("聊天室已經開了");
			if (!IsFromStaffPage || CurrentUserId is not { } staffId) throw new UserFacingException("聊天室沒有認出客服身分，請從後台的「即時客服」進入");
			var userId = Context.User!.FindFirstValue("sub")!;
			if (!(await _sessions.StaffWithAccessAsync([userId], Context.ConnectionAborted)).Contains(userId)) throw new UserFacingException("您的角色不能使用即時客服，請聯絡超級管理員");

			Context.Items[StateKey] = new Connection { StaffId = staffId };
			await Groups.AddToGroupAsync(Context.ConnectionId, StaffGroup);
			if (_presence.Staff.Add(staffId)) await TellStaffOnlineAsync(staffId, true);

			var rooms = await _sessions.GetRoomsAsync(Context.ConnectionAborted);
			rooms.ForEach(MarkOnline);
			return new ChatStaffOpenedDto(staffId, rooms);
		});

		public Task<ApiResponse<List<ChatStaffMessageDto>>> Read(int sessionId) => RunAsync(() =>
		{
			RequireStaff();
			return _sessions.GetMessagesAsync(sessionId, Context.ConnectionAborted);
		});

		/// <summary>接手一段對話。fromStaffId 是畫面上顯示的處理人，還沒有人接是 null</summary>
		public Task<ApiResponse<ChatRoomDto>> Take(int sessionId, int? fromStaffId) => RunAsync(async () =>
		{
			await _sessions.TakeAsync(sessionId, RequireStaff(), fromStaffId, CancellationToken.None);
			var room = await GetRoomAsync(sessionId);
			await Clients.OthersInGroup(StaffGroup).RoomChanged(room, null);
			return room;
		});

		/// <summary>回覆，同時接手這段對話</summary>
		public Task<ApiResponse<ChatRepliedDto>> Reply(int sessionId, int? fromStaffId, string? text) => RunAsync(async () =>
		{
			var (userId, message) = await _sessions.AddFromStaffAsync(sessionId, RequireStaff(), fromStaffId, CheckText(text), CancellationToken.None);
			await Clients.Group(CustomerKey(userId, sessionId)!).ReceiveMessage(message.ForCustomer());
			var room = await GetRoomAsync(sessionId);
			await Clients.OthersInGroup(StaffGroup).RoomChanged(room, message);
			return new ChatRepliedDto(room, message);
		});

		/// <summary>回傳自己的員工編號</summary>
		private int RequireStaff() => State?.StaffId ?? throw new UserFacingException("聊天室沒有認出客服身分，請重新整理");

		private async Task TellStaffOnlineAsync(int staffId, bool isOnline)
		{
			await Clients.Group(StaffGroup).ColleagueOnlineChanged(staffId, isOnline);
			await Clients.Group(CustomerGroup).StaffOnlineChanged(_presence.Staff.Any);
		}

		private async Task<ChatRoomDto> GetRoomAsync(int sessionId)
		{
			var room = await _sessions.GetRoomAsync(sessionId);
			MarkOnline(room);
			return room;
		}

		private void MarkOnline(ChatRoomDto room)
		{
			room.IsOnline = _presence.Customers.Contains(CustomerKey(room.UserId, room.SessionId)!);
			room.IsStaffOnline = room.StaffId is { } staffId && _presence.Staff.Contains(staffId);
		}

		#endregion

		public override Task OnConnectedAsync()
		{
			if (Context.User?.FindFirstValue("sub") is { } userId)
				_presence.Connected(Context.ConnectionId, new SignedInConnection(userId, Context.User.FindFirstValue(JwtTokenService.StampClaim), IsFromStaffPage, Context.Abort));
			return base.OnConnectedAsync();
		}

		public override async Task OnDisconnectedAsync(Exception? exception)
		{
			_presence.Disconnected(Context.ConnectionId);
			if (State is { } state)
			{
				if (state.StaffId is { } staffId)
				{
					if (_presence.Staff.Remove(staffId)) await TellStaffOnlineAsync(staffId, false);
				}
				else if (state.Customer is { } customer && _presence.Customers.Remove(customer))
				{
					// 會員可能是在別的分頁說的話，這個連線不知道是哪一段對話
					var sessionId = state.SessionId ?? (state.UserId is { } member ? await _sessions.FindByMemberAsync(member) : null);
					if (sessionId is { } id) await Clients.Group(StaffGroup).RoomOnlineChanged(id, false);
				}
			}
			await base.OnDisconnectedAsync(exception);
		}

		private static string CheckText(string? text)
		{
			var message = text?.Trim() ?? "";
			if (message.Length == 0) throw new UserFacingException("請輸入訊息");
			return message.Length <= ChatCodes.MaxMessageLength ? message : throw new UserFacingException($"訊息最多 {ChatCodes.MaxMessageLength} 字");
		}

		// 和 API 一樣：預期內的錯誤把原因交給畫面，其他的只記錄
		private async Task<ApiResponse<T>> RunAsync<T>(Func<Task<T>> work)
		{
			try
			{
				return ApiResponse<T>.Ok(await work());
			}
			catch (UserFacingException ex)
			{
				return ApiResponse<T>.Fail(ex.Message);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				_logger.LogError(ex, "聊天室處理失敗");
				return ApiResponse<T>.Fail("聊天室暫時無法使用，請稍後再試");
			}
		}
	}
}
