namespace tHerdBackend.SharedApi.Hubs
{
	/// <summary>
	/// 現在有哪些客服與客人連著。只記在這個程式的記憶體，
	/// 前台 API 要開兩台以上時要改用共用的地方（SignalR 也要設定 backplane）
	/// </summary>
	public class ChatPresence
	{
		private readonly object _lock = new();
		private readonly HashSet<string> _staff = [];
		private readonly Dictionary<string, int> _customers = [];

		public bool IsStaffOnline
		{
			get { lock (_lock) return _staff.Count > 0; }
		}

		/// <summary>回傳是不是第一位上線的客服</summary>
		public bool AddStaff(string connectionId)
		{
			lock (_lock) return _staff.Add(connectionId) && _staff.Count == 1;
		}

		/// <summary>回傳是不是最後一位離開的客服</summary>
		public bool RemoveStaff(string connectionId)
		{
			lock (_lock) return _staff.Remove(connectionId) && _staff.Count == 0;
		}

		public bool IsOnline(string customer)
		{
			lock (_lock) return _customers.ContainsKey(customer);
		}

		/// <summary>同一位客人可以開很多分頁。回傳是不是第一個</summary>
		public bool AddCustomer(string customer)
		{
			lock (_lock) return (_customers[customer] = _customers.GetValueOrDefault(customer) + 1) == 1;
		}

		/// <summary>回傳是不是最後一個分頁也關了</summary>
		public bool RemoveCustomer(string customer)
		{
			lock (_lock)
			{
				if (!_customers.TryGetValue(customer, out var count)) return false;
				if (count > 1)
				{
					_customers[customer] = count - 1;
					return false;
				}
				return _customers.Remove(customer);
			}
		}
	}
}
