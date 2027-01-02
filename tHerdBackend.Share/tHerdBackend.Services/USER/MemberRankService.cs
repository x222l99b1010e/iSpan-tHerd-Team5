using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using tHerdBackend.Core.DTOs.ORD;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	/// <summary>會員等級：依一年內的消費自動升降，規則在 MemberRankRules。級數與金額在 USER_MemberRank</summary>
	public class MemberRankService
	{
		private readonly tHerdDBContext _db;
		private readonly ILogger<MemberRankService> _logger;
		private List<RankLevelDto>? _levels;

		public MemberRankService(tHerdDBContext db, ILogger<MemberRankService> logger)
		{
			_db = db;
			_logger = logger;
		}

		private static DateOnly Today => DateOnly.FromDateTime(TaiwanTime.Today);

		private async Task<List<RankLevelDto>> LevelsAsync(CancellationToken ct)
			=> _levels ??= await _db.UserMemberRanks.AsNoTracking()
				.Where(r => r.IsActive)
				.OrderBy(r => r.TotalSpentForUpgrade)
				.Select(r => new RankLevelDto(r.MemberRankId, r.RankName, r.TotalSpentForUpgrade, r.TotalSpentForRenewal))
				.ToListAsync(ct);

		#region 查詢

		public async Task<MyRankDto> GetMineAsync(int userNumberId, CancellationToken ct = default)
		{
			var now = await StandingOf(_db.AspNetUsers.Where(u => u.UserNumberId == userNumberId)).FirstOrDefaultAsync(ct)
				?? throw new UserFacingException("找不到會員資料");
			var levels = await LevelsAsync(ct);
			return new MyRankDto
			{
				RankId = levels[MemberRankRules.IndexOf(levels, now.RankId)].RankId,
				ExpireDate = now.ExpireDate,
				Year = Today.Year,
				Spent = await SpentAsync(userNumberId, Today.Year, ct),
				Levels = levels
			};
		}

		/// <summary>異動紀錄，最近的在前面</summary>
		public async Task<List<RankHistoryDto>> GetHistoryAsync(int userNumberId, CancellationToken ct = default)
			=> await _db.UserMemberRankHistories.AsNoTracking()
				.Where(h => h.UserNumberId == userNumberId)
				.OrderByDescending(h => h.RankHistoryId)
				.Select(h => new RankHistoryDto(h.CreatedDate, h.FromRank.RankName, h.ToRank.RankName, h.ExpireDate, h.Reason, h.Amount))
				.ToListAsync(ct);

		private static IQueryable<RankStanding> StandingOf(IQueryable<AspNetUser> users)
			=> users.AsNoTracking().Select(u => new RankStanding(u.MemberRankId, u.MemberRankExpireDate));

		/// <summary>
		/// 這一年已完成訂單的小計減折扣，不含運費；部分退款的扣掉，整筆退款的不算。
		/// 完成之後在處理退換貨的還是算，等退款結案才扣。舊訂單沒有記完成日，用下單日
		/// </summary>
		private async Task<decimal> SpentAsync(int userNumberId, int year, CancellationToken ct)
		{
			var orders = _db.OrdOrders.Where(o => o.UserNumberId == userNumberId
				&& (o.OrderStatusId == OrderStatuses.Completed || (o.OrderStatusId == OrderStatuses.Returning && o.CompletedDate != null))
				&& o.PaymentStatus != PaymentStatuses.Refunded
				&& (o.CompletedDate ?? o.CreatedDate).Year == year);
			var paid = await orders.SumAsync(o => o.Subtotal - o.DiscountTotal, ct);
			var refunded = await _db.OrdReturnItems
				.Where(i => i.ReturnRequest.Status == ReturnStatuses.Done && orders.Any(o => o.OrderId == i.ReturnRequest.OrderId))
				.SumAsync(i => Math.Round(i.RefundQty * (i.RefundUnitAmount ?? 0), 0), ct);
			return paid - refunded;
		}

		#endregion

		#region 升降

		/// <summary>
		/// 鎖住這些訂單的會員。會影響等級的操作要在交易一開始、鎖訂單之前呼叫：
		/// 計算等級要讀會員的所有訂單，先鎖了自己的訂單才來等會員，兩邊就會互等
		/// </summary>
		public async Task LockMembersAsync(IReadOnlyCollection<int> orderIds, CancellationToken ct = default)
		{
			var members = await _db.OrdOrders.Where(o => orderIds.Contains(o.OrderId)).Select(o => o.UserNumberId).Distinct().ToListAsync(ct);
			await _db.AspNetUsers
				.FromSqlRaw("SELECT * FROM AspNetUsers WITH (UPDLOCK) WHERE UserNumberId IN (SELECT CAST([value] AS int) FROM OPENJSON({0}))", JsonSerializer.Serialize(members))
				.OrderBy(u => u.UserNumberId)
				.Select(u => u.UserNumberId)
				.ToListAsync(ct);
		}

		/// <summary>訂單完成、退貨或退款之後重新計算。回傳要告訴操作人員的事；等級沒變時是 null</summary>
		public Task<string?> RefreshAsync(int userNumberId, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				// 鎖住會員，同時有兩張訂單完成時，後面的會看到前面算完的等級
				var before = await StandingOf(_db.AspNetUsers.FromSql($"SELECT * FROM AspNetUsers WITH (UPDLOCK) WHERE UserNumberId = {userNumberId}")).FirstOrDefaultAsync(ct);
				if (before == null) return null;

				var levels = await LevelsAsync(ct);
				var today = Today;
				var now = before;
				while (now.ExpireDate is { } expired && expired < today)
					now = Record(userNumberId, MemberRankRules.OnExpired(levels, now, await SpentAsync(userNumberId, expired.Year, ct)));

				var yearStart = await YearStartAsync(userNumberId, today.Year, ct) ?? now;
				if (MemberRankRules.OnSpent(levels, now, yearStart, await SpentAsync(userNumberId, today.Year, ct), today.Year) is { } change)
					now = Record(userNumberId, change);
				if (now == before) return null;

				await _db.SaveChangesAsync(ct);
				// 換掉 ConcurrencyStamp，同時在改這位會員資料的人存檔時會被擋下，不會把等級寫回舊的
				await _db.AspNetUsers.Where(u => u.UserNumberId == userNumberId).ExecuteUpdateAsync(set => set
					.SetProperty(u => u.MemberRankId, now.RankId)
					.SetProperty(u => u.MemberRankExpireDate, now.ExpireDate)
					.SetProperty(u => u.ConcurrencyStamp, Guid.NewGuid().ToString()), ct);

				if (now.RankId == before.RankId) return null;
				var (from, to) = (MemberRankRules.IndexOf(levels, before.RankId), MemberRankRules.IndexOf(levels, now.RankId));
				return $"會員等級{(to > from ? "升為" : "改為")}「{levels[to].Name}」" + (now.ExpireDate is { } until ? $"，有效到 {until:yyyy/MM/dd}" : "");
			}, ct);

		private RankStanding Record(int userNumberId, RankChange change)
		{
			_db.UserMemberRankHistories.Add(new UserMemberRankHistory
			{
				UserNumberId = userNumberId,
				FromRankId = change.From.RankId,
				FromExpireDate = change.From.ExpireDate,
				ToRankId = change.To.RankId,
				ExpireDate = change.To.ExpireDate,
				Reason = change.Reason,
				Amount = change.Amount,
				CreatedDate = TaiwanTime.Now
			});
			return change.To;
		}

		/// <summary>今年第一次升級之前的等級；今年沒有升級過是 null</summary>
		private Task<RankStanding?> YearStartAsync(int userNumberId, int year, CancellationToken ct)
			=> _db.UserMemberRankHistories.AsNoTracking()
				.Where(h => h.UserNumberId == userNumberId && h.Reason == RankChangeReasons.Upgrade && h.CreatedDate.Year == year)
				.OrderBy(h => h.RankHistoryId)
				.Select(h => new RankStanding(h.FromRankId, h.FromExpireDate))
				.FirstOrDefaultAsync(ct);

		/// <summary>一輪最多處理幾位</summary>
		public const int ExpiredBatch = 200;

		/// <summary>
		/// 等級到期的會員逐一保級或降級，一輪最多 <see cref="ExpiredBatch"/> 位。
		/// after 是上一輪處理到的會員編號，下一輪從後面接著做，一直失敗的人才不會永遠排在最前面擋住別人
		/// </summary>
		/// <returns>這一輪處理幾位，以及下一輪要從哪裡接著做；已經做到最後一位是 0</returns>
		public async Task<(int Count, int Next)> CheckExpiredAsync(int after = 0, CancellationToken ct = default)
		{
			var today = Today;
			var checkedCount = 0;
			var expired = await _db.AspNetUsers.Where(u => u.MemberRankExpireDate < today && u.UserNumberId > after)
				.OrderBy(u => u.UserNumberId).Take(ExpiredBatch).Select(u => u.UserNumberId).ToListAsync(ct);
			foreach (var userNumberId in expired)
			{
				try
				{
					await RefreshAsync(userNumberId, ct);
					checkedCount++;
				}
				catch (Exception ex) when (ex is not OperationCanceledException)
				{
					_logger.LogError(ex, "會員 {UserNumberId} 的等級到期，重新計算失敗，下一輪再試", userNumberId);
				}
			}
			return (checkedCount, expired.Count == ExpiredBatch ? expired[^1] : 0);
		}

		#endregion
	}
}
