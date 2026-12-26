using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Helpers
{
	/// <summary>
	/// 會員的黑名單。生效期間不能下單、不能買付費文章；登入、看訂單、付已經成立的訂單、退換貨與客服不受影響
	/// </summary>
	public static class MemberBlocks
	{
		public const string Active = "Active";
		public const string Closed = "Closed";

		/// <summary>給會員看的說明，不寫列入的原因</summary>
		public const string CannotBuy = "您的帳號目前不能購買，請聯絡客服";

		/// <summary>黑名單的開始、結束日是台灣日期</summary>
		public static DateOnly Today => DateOnly.FromDateTime(TaiwanTime.Today);

		/// <summary>還沒結束的紀錄（包含還沒開始的）</summary>
		public static IQueryable<UserBlockHistory> NotEnded(this IQueryable<UserBlockHistory> blocks)
		{
			var today = Today;
			return blocks.Where(b => b.Status == Active && (b.EndDate == null || b.EndDate >= today));
		}

		/// <summary>今天生效中的紀錄；開始日與結束日都含當天</summary>
		public static IQueryable<UserBlockHistory> InEffect(this IQueryable<UserBlockHistory> blocks)
		{
			var today = Today;
			return blocks.NotEnded().Where(b => b.StartDate <= today);
		}

		public static Task<bool> IsBlockedAsync(this tHerdDBContext db, int userNumberId, CancellationToken ct = default)
			=> db.UserBlockHistories.InEffect().AnyAsync(b => b.UserNumberId == userNumberId, ct);

		public static async Task EnsureCanBuyAsync(this tHerdDBContext db, int userNumberId, CancellationToken ct = default)
		{
			if (await db.IsBlockedAsync(userNumberId, ct)) throw new UserFacingException(CannotBuy);
		}
	}
}
