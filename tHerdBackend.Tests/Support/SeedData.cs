using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Tests.Support
{
	/// <summary>每個測試都用得到的基本資料：代碼表、會員等級、付款方式、角色</summary>
	public static class SeedData
	{
		private const int Creator = 0;

		public static readonly string[] Modules = ["CNT", "CS", "MKT", "ORD", "PROD", "SUP", "SYS", "USER"];

		/// <summary>等級代碼、升級金額、保級金額，和正式資料庫相同；名稱直接用代碼</summary>
		private static readonly (string Id, decimal Upgrade, decimal Renewal)[] MemberRanks =
			[("MR001", 0, 0), ("MR006", 1000, 700), ("MR002", 3000, 2000), ("MR003", 15000, 10000), ("MR005", 30000, 20000), ("MR004", 50000, 35000)];

		private const string CreditCardCode = "01";

		public static async Task AddAsync(tHerdDBContext db)
		{
			AddCodes(db, "SYS", "01", Modules);
			AddCodes(db, "ORD", PaymentStatuses.CodeId, PaymentStatuses.All);
			AddCodes(db, "ORD", ShippingStatuses.CodeId, ShippingStatuses.All);
			AddCodes(db, "ORD", OrderStatuses.CodeId, OrderStatuses.All);
			AddCodes(db, "ORD", ReturnCodes.TypeCodeId, [ReturnCodes.Refund, ReturnCodes.Reship]);
			AddCodes(db, "ORD", ReturnCodes.ReasonCodeId, ["broken", ReturnCodes.Unwanted]);
			db.UserMemberRanks.AddRange(MemberRanks.Select(r => new UserMemberRank { MemberRankId = r.Id, RankName = r.Id, TotalSpentForUpgrade = r.Upgrade, TotalSpentForRenewal = r.Renewal, IsActive = true }));
			db.OrdPaymentConfigs.Add(new OrdPaymentConfig { PaymentCode = CreditCardCode, PaymentName = "信用卡" });
			db.AspNetRoles.AddRange(new[] { RoleNames.SuperAdmin, RoleNames.Member }.Select(NewRole));
			await db.SaveChangesAsync();
		}

		public static AspNetRole NewRole(string name) => new()
		{
			Id = Guid.NewGuid().ToString(),
			Name = name,
			NormalizedName = name.ToUpperInvariant(),
			CreatedDate = TaiwanTime.Now,
			Creator = Creator
		};

		private static void AddCodes(tHerdDBContext db, string module, string codeId, IEnumerable<string> codes)
			=> db.SysCodes.AddRange(codes.Select(code => new SysCode
			{
				ModuleId = module,
				CodeId = codeId,
				CodeNo = code,
				CodeDesc = code,
				Creator = Creator,
				CreatedDate = TaiwanTime.Now,
				IsActive = true
			}));
	}
}
