using System.Collections.Concurrent;

namespace tHerdBackend.SharedApi.Hubs
{
	/// <summary>
	/// 現在有哪些客服與客人連著。只記在這個程式的記憶體，
	/// 前台 API 要開兩台以上時要改用共用的地方（SignalR 也要設定 backplane）
	/// </summary>
	public class ChatPresence
	{
		/// <summary>員工編號</summary>
		public OnlinePeople<int> Staff { get; } = new();

		/// <summary>客人的代號，見 ChatHub 的 CustomerKey</summary>
		public OnlinePeople<string> Customers { get; } = new();

		private readonly ConcurrentDictionary<string, SignedInConnection> _signedIn = new();

		/// <summary>有登入的連線，會員和客服都算</summary>
		public IReadOnlyCollection<SignedInConnection> SignedIn => _signedIn.Values.ToList();

		public void Connected(string connectionId, SignedInConnection connection) => _signedIn[connectionId] = connection;

		public void Disconnected(string connectionId) => _signedIn.TryRemove(connectionId, out _);
	}

	/// <summary>一個有登入的連線。Stamp 是登入當時的帳號指紋，見 JwtTokenService.Fingerprint；IsStaff 是從後台的「即時客服」連來的</summary>
	public sealed record SignedInConnection(string UserId, string? Stamp, bool IsStaff, Action Abort);

	/// <summary>同一個人可以同時開很多分頁，最後一個關掉才算離線</summary>
	public sealed class OnlinePeople<TKey> where TKey : notnull
	{
		private readonly object _lock = new();
		private readonly Dictionary<TKey, int> _tabs = [];

		public bool Any
		{
			get { lock (_lock) return _tabs.Count > 0; }
		}

		public bool Contains(TKey person)
		{
			lock (_lock) return _tabs.ContainsKey(person);
		}

		/// <summary>回傳是不是這個人的第一個分頁</summary>
		public bool Add(TKey person)
		{
			lock (_lock) return (_tabs[person] = _tabs.GetValueOrDefault(person) + 1) == 1;
		}

		/// <summary>回傳是不是這個人的最後一個分頁也關了</summary>
		public bool Remove(TKey person)
		{
			lock (_lock)
			{
				if (!_tabs.TryGetValue(person, out var count)) return false;
				if (count == 1) return _tabs.Remove(person);
				_tabs[person] = count - 1;
				return false;
			}
		}
	}
}
