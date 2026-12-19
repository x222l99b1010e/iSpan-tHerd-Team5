using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace tHerdBackend.SharedApi.Hubs
{
	/// <summary>
	/// 即時客服聊天室。
	/// - 身分只看 JWT：帶 Member 以外角色的是客服（後台聊天頁向後台取 token），其他登入者是會員，沒帶 token 是訪客。
	/// - 房間由伺服器決定：會員固定在「member-會員編號」、訪客固定在「guest-連線編號」，前端傳的房間只對客服有效。
	/// - 客服加入「cs-staff」群組，收得到所有房間的訊息；客服回覆時指定房間。
	/// - 訊息以純文字傳送，前端一律用文字顯示。
	/// </summary>
	public class ChatHub : Hub
	{
		public const int MaxMessageLength = 1000;
		private const string StaffGroup = "cs-staff";
		private const string MemberRole = "Member";

		private static readonly Regex RoomPattern = new(@"^(member-\d{1,10}|guest-[A-Za-z0-9_-]{1,64})$",
			RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

		/// <summary>連線編號 → 身分（斷線時移除）</summary>
		private static readonly ConcurrentDictionary<string, ChatUserInfo> _connections = new();

		public sealed class ChatUserInfo
		{
			public string DisplayName { get; init; } = "";
			public bool IsStaff { get; init; }
			public string? Room { get; init; } // 客服為 null
		}

		private ChatUserInfo Resolve()
		{
			if (_connections.TryGetValue(Context.ConnectionId, out var cached))
				return cached;

			var user = Context.User;
			var info = new ChatUserInfo();
			if (user?.Identity?.IsAuthenticated == true)
			{
				var name = user.FindFirst("name")?.Value?.Trim();
				var roles = user.FindAll("role").Select(r => r.Value).ToList();
				var isStaff = roles.Any(r => !string.Equals(r, MemberRole, StringComparison.OrdinalIgnoreCase));
				var numberId = int.TryParse(user.FindFirst("user_number_id")?.Value, out var n) && n > 0 ? n : (int?)null;

				if (isStaff)
				{
					info = new ChatUserInfo { DisplayName = $"{(string.IsNullOrEmpty(name) ? "客服人員" : name)}(客服)", IsStaff = true };
				}
				else if (numberId.HasValue)
				{
					info = new ChatUserInfo
					{
						DisplayName = string.IsNullOrEmpty(name) ? $"會員{numberId}" : name,
						Room = $"member-{numberId}"
					};
				}
			}

			if (!info.IsStaff && info.Room == null)
				info = new ChatUserInfo { DisplayName = "訪客", Room = $"guest-{Context.ConnectionId}" };

			_connections[Context.ConnectionId] = info;
			return info;
		}

		public override async Task OnConnectedAsync()
		{
			var me = Resolve();
			if (me.IsStaff)
				await Groups.AddToGroupAsync(Context.ConnectionId, StaffGroup);
			else
				await Groups.AddToGroupAsync(Context.ConnectionId, me.Room!);

			await Clients.Caller.SendAsync("ReceiveMessage", "系統", $"{me.DisplayName} 已連線", me.Room);
			await base.OnConnectedAsync();
		}

		public override async Task OnDisconnectedAsync(Exception? exception)
		{
			if (_connections.TryRemove(Context.ConnectionId, out var me) && !me.IsStaff)
			{
				// 只通知客服，不廣播給其他會員
				await Clients.Group(StaffGroup).SendAsync("ReceiveMessage", "系統", $"{me.DisplayName} 已離線", me.Room);
			}
			await base.OnDisconnectedAsync(exception);
		}

		/// <summary>會員、訪客：房間固定，參數忽略。客服已在客服群組收全部房間的訊息，不另外加入房間（避免重複收到）。</summary>
		public async Task JoinChat(string? chatId)
		{
			var me = Resolve();
			if (!me.IsStaff)
			{
				await Clients.Group(StaffGroup).SendAsync("ReceiveMessage", "系統", $"{me.DisplayName} 已加入聊天室", me.Room);
				await Clients.Caller.SendAsync("ReceiveMessage", "系統", "已加入聊天室，請輸入您的問題", me.Room);
				return;
			}

			await Clients.Caller.SendAsync("ReceiveMessage", "系統", "已進入客服模式，會收到所有聊天室的訊息", null);
		}

		/// <summary>會員、訪客：送到自己的房間與客服。客服：送到指定房間（必填）與其他客服。</summary>
		public async Task SendMessage(string? chatId, string? message)
		{
			var text = message?.Trim() ?? "";
			if (text.Length == 0)
				return;
			if (text.Length > MaxMessageLength)
			{
				await Clients.Caller.SendAsync("ReceiveMessage", "系統", $"訊息最多 {MaxMessageLength} 字", null);
				return;
			}

			var me = Resolve();
			string room;
			if (me.IsStaff)
			{
				if (chatId == null || !RoomPattern.IsMatch(chatId))
				{
					await Clients.Caller.SendAsync("ReceiveMessage", "系統", "請先選擇要回覆的聊天室", null);
					return;
				}
				room = chatId;
			}
			else
			{
				room = me.Room!;
			}

			// 房間內的會員與全部客服都收到（客服只在客服群組，不會重複收到）
			await Clients.Groups(room, StaffGroup).SendAsync("ReceiveMessage", me.DisplayName, text, room);
		}
	}
}
