using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.MKT
{
	public class CampaignAdminService : ICampaignAdminService
	{
		private const string NotFound = "找不到這個活動，可能已經被刪除，請重新整理";
		private const string InUse = "這個活動底下還有優惠券，不能刪除。不再使用的活動請改用停用";

		private readonly tHerdDBContext _db;

		public CampaignAdminService(tHerdDBContext db) => _db = db;

		#region 查詢

		private IQueryable<CampaignRowDto> Rows(IQueryable<MktCampaign> campaigns)
			=> campaigns.AsNoTracking().Select(c => new CampaignRowDto
			{
				Id = c.CampaignId,
				Name = c.CampaignName,
				Enabled = c.IsActive,
				StartDate = c.StartDate,
				EndDate = c.EndDate,
				Description = c.CampaignDescription,
				CouponCount = c.MktCoupons.Count
			});

		public async Task<(int Total, int Filtered, List<CampaignRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(MktFilter filter, ListQuery list, CancellationToken ct = default)
		{
			IQueryable<MktCampaign> campaigns = _db.MktCampaigns;
			var total = await campaigns.CountAsync(ct);
			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword))
				campaigns = campaigns.Where(c => c.CampaignName.Contains(keyword) || c.CampaignDescription.Contains(keyword));

			return await Rows(campaigns).ToPageAsync(total, filter.Tab, list,
				rows => list.SortBy == "couponCount" ? rows.Sort(r => r.CouponCount, list.Descending) : null, ct);
		}

		public Task<List<MktEventDto>> GetEventsAsync(DateTime from, DateTime to, CancellationToken ct = default)
			=> Rows(_db.MktCampaigns).ToEventsAsync(from, to, ct);

		public async Task<CampaignFormDto?> GetFormAsync(int? id, CancellationToken ct = default)
		{
			if (id == null) return new CampaignFormDto { StartDate = TaiwanTime.Today };
			var form = await _db.MktCampaigns.AsNoTracking()
				.Where(c => c.CampaignId == id)
				.Select(c => new CampaignFormDto
				{
					CampaignId = c.CampaignId,
					Version = (c.RevisedDate ?? c.CreatedDate).Ticks,
					CampaignName = c.CampaignName,
					CampaignDescription = c.CampaignDescription,
					StartDate = c.StartDate,
					EndDate = c.EndDate,
					IsActive = c.IsActive,
					CouponCount = c.MktCoupons.Count,
					Audit = new AuditInfoDto
					{
						CreatorId = c.Creator,
						CreatorName = _db.AspNetUsers.Where(u => u.UserNumberId == c.Creator).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
						CreatedDate = c.CreatedDate,
						ReviserId = c.Reviser,
						ReviserName = _db.AspNetUsers.Where(u => u.UserNumberId == c.Reviser).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
						RevisedDate = c.RevisedDate
					}
				})
				.FirstOrDefaultAsync(ct);
			if (form == null) return null;

			var now = TaiwanTime.Now;
			form.OpenCoupons = await OpenCoupons(id.Value, now).OrderBy(c => c.StartDate).ThenBy(c => c.CouponId).Select(c => c.CouponName).ToListAsync(ct);
			form.UsableClaimedQty = await _db.AllWalletCoupons(now).CountAsync(x => x.Coupon.CampaignId == id && x.IsUsable, ct);
			return form;
		}

		/// <summary>活動底下啟用中、還沒結束的優惠券</summary>
		private IQueryable<MktCoupon> OpenCoupons(int campaignId, DateTime now)
			=> _db.MktCoupons.Where(c => c.CampaignId == campaignId && c.IsActive && (c.EndDate == null || c.EndDate >= now));

		#endregion

		#region 存檔

		public Task<(string Message, List<FieldError> Errors)> SaveAsync(CampaignEditDto form, int userId, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var name = form.CampaignName.Trim();
				var start = form.StartDate!.Value.Date;
				var end = form.EndDate?.Date;
				var now = TaiwanTime.Now;
				var stopCoupons = !form.IsActive && form.StopCoupons;
				var errors = new List<FieldError>();
				if (end < start) errors.Add(new FieldError(nameof(form.EndDate), "結束日期不能早於開始日期"));

				MktCampaign campaign;
				if (form.CampaignId == 0)
				{
					campaign = new MktCampaign { CampaignType = MktCodes.CampaignType, Creator = userId, CreatedDate = now };
					_db.MktCampaigns.Add(campaign);
				}
				else
				{
					campaign = await LockAsync(_db, form.CampaignId, ct) ?? throw new UserFacingException(NotFound);
					if ((campaign.RevisedDate ?? campaign.CreatedDate).Ticks != form.Version)
						throw new UserFacingException(UserFacingException.ChangedByOthers);
					if (errors.Count == 0 && (start != campaign.StartDate || end != campaign.EndDate))
						errors.AddRange(await CheckCouponsAsync(form.CampaignId, start, end, stopCoupons ? now : null, ct));
					campaign.Reviser = userId;
					campaign.RevisedDate = now;
				}
				if (errors.Count > 0)
				{
					_db.ChangeTracker.Clear();
					return ("", errors);
				}

				// 優惠券要在活動寫入之前處理：會員領券是先鎖券再讀活動，活動先寫入的話兩邊會互相等
				var coupons = OpenCoupons(form.CampaignId, now);
				var stopped = stopCoupons ? await StopAsync(coupons, ct) : 0;
				var stillOn = campaign.IsActive && !form.IsActive ? await coupons.CountAsync(ct) : 0;

				campaign.CampaignName = name;
				campaign.CampaignDescription = string.IsNullOrWhiteSpace(form.CampaignDescription) ? null : form.CampaignDescription.Trim();
				campaign.StartDate = start;
				campaign.EndDate = end;
				campaign.IsActive = form.IsActive;
				campaign.Status = MktCodes.CampaignStatus(form.IsActive);
				await _db.SaveChangesAsync(ct);

				var message = $"活動「{name}」已儲存";
				if (stopped > 0) message += $"，底下 {stopped} 張優惠券也停用了";
				if (stillOn > 0) message += $"\n底下還有 {stillOn} 張優惠券是啟用的，會員照樣能領取與使用，不要的話請到優惠券管理停用";
				return (message, errors);
			}, ct);

		private static Task<int> StopAsync(IQueryable<MktCoupon> coupons, CancellationToken ct)
		{
			var status = MktCodes.CouponStatus(false);
			return coupons.ExecuteUpdateAsync(set => set.SetProperty(c => c.IsActive, false).SetProperty(c => c.Status, status), ct);
		}

		/// <summary>優惠券存檔時也鎖同一列，兩邊同時改期間才不會各自通過檢查</summary>
		internal static async Task<MktCampaign?> LockAsync(tHerdDBContext db, int id, CancellationToken ct)
			=> await db.MktCampaigns
				.FromSql($"SELECT * FROM MKT_Campaign WITH (UPDLOCK) WHERE CampaignId = {id}")
				.FirstOrDefaultAsync(ct);

		/// <summary>
		/// 活動改期後，底下的優惠券要還在期間內。
		/// 開始日連停用的券都要看：資料庫的觸發程序會擋下「比活動早開始的券」的任何修改，之後連停用、領取都會失敗。
		/// stopping 有值代表這次會一起停用這個時間還沒結束的券，結束日就不用看它們
		/// </summary>
		private async Task<List<FieldError>> CheckCouponsAsync(int campaignId, DateTime start, DateTime? end, DateTime? stopping, CancellationToken ct)
		{
			var closed = end?.AddDays(1);
			var outside = await _db.MktCoupons.AsNoTracking()
				.Where(c => c.CampaignId == campaignId && (c.StartDate < start
					|| (closed != null && c.IsActive && (c.StartDate >= closed || c.EndDate == null || c.EndDate >= closed)
						&& (stopping == null || c.EndDate < stopping))))
				.OrderBy(c => c.StartDate).ThenBy(c => c.CouponId)
				.Select(c => new { c.CouponName, TooEarly = c.StartDate < start })
				.ToListAsync(ct);

			var errors = new List<FieldError>();
			var early = outside.Where(c => c.TooEarly).Select(c => c.CouponName).ToList();
			if (early.Count > 0) errors.Add(new FieldError(nameof(CampaignEditDto.StartDate), $"底下有優惠券比這天早開始，請先改優惠券：{Names(early)}"));
			var late = outside.Where(c => !c.TooEarly).Select(c => c.CouponName).ToList();
			if (late.Count > 0) errors.Add(new FieldError(nameof(CampaignEditDto.EndDate), $"底下有啟用的優惠券超過這天，請先改期間或停用：{Names(late)}"));
			return errors;
		}

		private static string Names(List<string> names)
		{
			const int max = 5;
			return string.Join('、', names.Take(max)) + (names.Count > max ? $" 等 {names.Count} 張" : "");
		}

		public async Task DeleteAsync(int id, CancellationToken ct = default)
		{
			try
			{
				if (await _db.MktCampaigns.Where(c => c.CampaignId == id).ExecuteDeleteAsync(ct) == 0)
					throw new UserFacingException(NotFound);
			}
			catch (Exception ex) when (SqlErrors.IsForeignKey(ex))
			{
				throw new UserFacingException(InUse);
			}
		}

		#endregion
	}
}
