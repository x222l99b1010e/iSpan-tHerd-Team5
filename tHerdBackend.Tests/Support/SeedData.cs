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
		private static readonly string[] MemberRanks = ["MR001", "MR002", "MR003", "MR004"];
		private const string CreditCardCode = "01";

		public static async Task AddAsync(tHerdDBContext db)
		{
			AddCodes(db, "SYS", "01", Modules);
			AddCodes(db, "ORD", PaymentStatuses.CodeId, PaymentStatuses.All);
			AddCodes(db, "ORD", ShippingStatuses.CodeId, ShippingStatuses.All);
			AddCodes(db, "ORD", OrderStatuses.CodeId, OrderStatuses.All);
			db.UserMemberRanks.AddRange(MemberRanks.Select(id => new UserMemberRank { MemberRankId = id, RankName = id, RankDescription = "", IsActive = true }));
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
