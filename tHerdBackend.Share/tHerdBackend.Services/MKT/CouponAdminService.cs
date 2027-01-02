using System.Globalization;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.MKT
{
	public class CouponAdminService : ICouponAdminService
	{
		private const string NotFound = "找不到這張優惠券，可能已經被刪除，請重新整理";
		private const string InUse = "這張優惠券已經有會員領取或訂單使用，不能刪除，請改用停用";

		private readonly tHerdDBContext _db;

		public CouponAdminService(tHerdDBContext db) => _db = db;

		#region 查詢

		private static IQueryable<CouponRowDto> Rows(IQueryable<MktCoupon> coupons)
			=> coupons.AsNoTracking().Select(c => new CouponRowDto
			{
				Id = c.CouponId,
				Name = c.CouponName,
				Enabled = c.IsActive,
				StartDate = c.StartDate,
				EndDate = c.EndDate,
				Code = c.CouponCode,
				Campaign = c.Campaign.CampaignName,
				Ranks = c.MemberRanks.OrderBy(r => r.TotalSpentForUpgrade).Select(r => r.RankName).ToList(),
				Threshold = c.Rule.DefaultCondition,
				Amount = c.DiscountAmount,
				Percent = c.DiscountPercent,
				LeftQty = c.LeftQty,
				TotQty = c.TotQty
			});

		public async Task<(int Total, int Filtered, List<CouponRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(MktFilter filter, ListQuery list, CancellationToken ct = default)
		{
			IQueryable<MktCoupon> coupons = _db.MktCoupons;
			var total = await coupons.CountAsync(ct);
			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword))
				coupons = coupons.Where(c => c.CouponName.Contains(keyword) || c.CouponCode.Contains(keyword) || c.Campaign.CampaignName.Contains(keyword));

			var page = await Rows(coupons).ToPageAsync(total, filter.Tab, list,
				rows => list.SortBy == "leftQty" ? rows.Sort(r => r.LeftQty, list.Descending) : null, ct);
			foreach (var row in page.Rows) row.Threshold = CouponRuleOptionDto.ThresholdText(row.Threshold);
			return page;
		}

		public Task<List<MktEventDto>> GetEventsAsync(DateTime from, DateTime to, CancellationToken ct = default)
			=> Rows(_db.MktCoupons).ToEventsAsync(from, to, ct);

		public async Task<CouponFormDto?> GetFormAsync(int? id, CancellationToken ct = default)
		{
			var form = new CouponFormDto();
			if (id != null)
			{
				var coupon = await _db.MktCoupons.AsNoTracking().Include(c => c.MemberRanks).FirstOrDefaultAsync(c => c.CouponId == id, ct);
				if (coupon == null) return null;
				form = new CouponFormDto
				{
					CouponId = coupon.CouponId,
					Version = VersionOf(coupon),
					CampaignId = coupon.CampaignId,
					RuleId = coupon.RuleId,
					CouponName = coupon.CouponName,
					CouponCode = coupon.CouponCode,
					StartDate = coupon.StartDate,
					EndDate = coupon.EndDate,
					DiscountType = coupon.DiscountAmount is > 0 ? CouponEditDto.ByAmount : CouponEditDto.ByPercent,
					Discount = (int?)(coupon.DiscountAmount is > 0 ? coupon.DiscountAmount : coupon.DiscountPercent),
					TotQty = coupon.TotQty,
					UserLimit = coupon.UserLimit,
					IsYearly = coupon.IsYearly,
					RankIds = RankIdsOf(coupon),
					ValidHours = coupon.ValidHours,
					IsActive = coupon.IsActive,
					IsReserved = MktCouponService.IsReserved(coupon.CouponName, coupon.CouponCode),
					LeftQty = coupon.LeftQty,
					ClaimedQty = await _db.UserCouponWallets.CountAsync(w => w.CouponId == id, ct),
					Audit = new AuditInfoDto
					{
						CreatorId = coupon.Creator,
						CreatorName = await _db.AspNetUsers.Where(u => u.UserNumberId == coupon.Creator).Select(u => u.LastName + u.FirstName).FirstOrDefaultAsync(ct),
						CreatedDate = coupon.CreatedDate
					}
				};
			}

			var today = TaiwanTime.Today;
			form.Campaigns = (await _db.MktCampaigns.AsNoTracking()
					.Where(c => c.CampaignId == form.CampaignId || (c.IsActive && (c.EndDate == null || c.EndDate >= today)))
					.OrderByDescending(c => c.StartDate).ThenByDescending(c => c.CampaignId)
					.Select(c => new { c.CampaignId, c.CampaignName, c.StartDate, c.EndDate, c.IsActive })
					.ToListAsync(ct))
				.ConvertAll(c => new CampaignOptionDto(c.CampaignId, c.CampaignName, c.StartDate, c.EndDate,
					!c.IsActive ? "已停用" : c.EndDate < today ? "已結束" : null));
			form.Rules = (await _db.MktCouponRules.AsNoTracking()
					.Where(r => r.RuleId == form.RuleId || r.IsActive)
					.Select(r => new CouponRuleOptionDto(r.RuleId, r.DefaultCondition, r.Description, r.IsActive))
					.ToListAsync(ct))
				.OrderBy(r => Amount(r.Threshold)).ThenBy(r => r.RuleId).ToList();
			form.Ranks = await _db.UserMemberRanks.AsNoTracking()
				.Where(r => r.IsActive || form.RankIds.Contains(r.MemberRankId))
				.OrderBy(r => r.TotalSpentForUpgrade)
				.Select(r => new RankOptionDto(r.MemberRankId, r.RankName))
				.ToListAsync(ct);
			return form;
		}

		private static List<string> RankIdsOf(MktCoupon coupon) => coupon.MemberRanks.Select(r => r.MemberRankId).Order(StringComparer.Ordinal).ToList();

		// 優惠券沒有異動時間欄位。剩餘數量會因為會員領取一直變，不算在內
		private static string VersionOf(MktCoupon c)
			=> ContentVersion.Of(c.CampaignId, c.RuleId, c.CouponName, c.CouponCode, c.StartDate, c.EndDate,
				c.DiscountAmount, c.DiscountPercent, c.TotQty, c.UserLimit, c.IsYearly, string.Join(',', RankIdsOf(c)), c.ValidHours, c.IsActive);

		private static decimal Amount(string? threshold) => decimal.TryParse(threshold, out var amount) ? amount : decimal.MaxValue;

		#endregion

		#region 存檔

		public Task<(string Message, List<FieldError> Errors)> SaveAsync(CouponEditDto form, int userId, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				form.CouponName = form.CouponName.Trim();
				form.CouponCode = form.CouponCode.Trim();

				// 先鎖活動再鎖券，順序和活動存檔、會員領券一致，不會互相卡住
				var campaign = await CampaignAdminService.LockAsync(_db, form.CampaignId!.Value, ct);
				MktCoupon? coupon = null;
				if (form.CouponId != 0)
				{
					coupon = await _db.MktCoupons.FromSql($"SELECT * FROM MKT_Coupon WITH (UPDLOCK) WHERE CouponId = {form.CouponId}").Include(c => c.MemberRanks).FirstOrDefaultAsync(ct)
						?? throw new UserFacingException(NotFound);
					if (VersionOf(coupon) != form.Version) throw new UserFacingException(UserFacingException.ChangedByOthers);
				}

				var errors = await CheckAsync(form, coupon, campaign, ct);
				if (errors.Count > 0) return ("", errors);

				if (coupon == null)
				{
					coupon = new MktCoupon { LeftQty = form.TotQty!.Value, Creator = userId, CreatedDate = TaiwanTime.Now };
					_db.MktCoupons.Add(coupon);
				}
				else if (form.TotQty != coupon.TotQty)
				{
					var claimed = await _db.UserCouponWallets.CountAsync(w => w.CouponId == coupon.CouponId, ct);
					if (form.TotQty < claimed)
						return ("", [new FieldError(nameof(form.TotQty), $"會員已經領走 {claimed} 張，總數量不能比這個少")]);
					// 剩餘跟著總數量增減，最多到還沒領的張數
					coupon.LeftQty = Math.Clamp(coupon.LeftQty + form.TotQty!.Value - coupon.TotQty, 0, form.TotQty.Value - claimed);
				}

				var byPercent = form.DiscountType == CouponEditDto.ByPercent;
				coupon.CampaignId = form.CampaignId.Value;
				coupon.RuleId = form.RuleId!.Value;
				coupon.CouponName = form.CouponName;
				coupon.CouponCode = form.CouponCode;
				coupon.StartDate = form.StartDate!.Value;
				coupon.EndDate = form.EndDate;
				coupon.DiscountAmount = byPercent ? null : form.Discount;
				coupon.DiscountPercent = byPercent ? form.Discount : null;
				coupon.TotQty = form.TotQty!.Value;
				coupon.UserLimit = form.UserLimit!.Value;
				coupon.IsYearly = form.IsYearly;
				coupon.MemberRanks = await _db.UserMemberRanks.Where(r => form.RankIds.Contains(r.MemberRankId)).ToListAsync(ct);
				coupon.ValidHours = form.ValidHours!.Value;
				coupon.IsActive = form.IsActive;
				coupon.Status = MktCodes.CouponStatus(form.IsActive);
				try
				{
					await _db.SaveChangesAsync(ct);
				}
				catch (DbUpdateException ex) when (SqlErrors.IsDuplicate(ex))
				{
					// 檢查完到存檔之間，別人剛好用掉同樣的名稱或優惠碼
					throw new UserFacingException("優惠券名稱或優惠碼剛被別人用掉了，請換一個再儲存");
				}
				return ($"優惠券「{coupon.CouponName}」已儲存", errors);
			}, ct);

		private async Task<List<FieldError>> CheckAsync(CouponEditDto form, MktCoupon? original, MktCampaign? campaign, CancellationToken ct)
		{
			var errors = new List<FieldError>();
			void Add(string field, string message) => errors.Add(new FieldError(field, message));

			CheckPeriod(form, original, campaign, Add);

			if (form.RuleId != original?.RuleId && !await _db.MktCouponRules.AnyAsync(r => r.RuleId == form.RuleId && r.IsActive, ct))
				Add(nameof(form.RuleId), "這個使用門檻已經停用或刪除，請換一個");
			if (form.DiscountType is not (CouponEditDto.ByAmount or CouponEditDto.ByPercent)) Add(nameof(form.Discount), "請選擇折抵方式");
			if (form.DiscountType == CouponEditDto.ByPercent && form.Discount > 100) Add(nameof(form.Discount), "百分比請填 1 到 100");

			// 生日禮、新客優惠、翻牌遊戲與推薦碼的券靠名稱與優惠碼辨識：這些券不能改，一般券也不能取成這樣
			if (original != null && MktCouponService.IsReserved(original.CouponName, original.CouponCode))
			{
				form.CouponName = original.CouponName;
				form.CouponCode = original.CouponCode;
				return errors;
			}
			if (MktCouponService.IsReserved(form.CouponName, null)) Add(nameof(form.CouponName), "這個名稱是系統保留給生日禮與新客優惠券的，請換一個");
			else if (await _db.MktCoupons.AnyAsync(c => c.CouponId != form.CouponId && c.CouponName == form.CouponName, ct))
				Add(nameof(form.CouponName), "已經有同名的優惠券");
			if (MktCouponService.IsReserved(null, form.CouponCode)) Add(nameof(form.CouponCode), "這個優惠碼是系統保留給翻牌遊戲與推薦碼券的，請換一個");
			else if (await _db.MktCoupons.AnyAsync(c => c.CouponId != form.CouponId && c.CouponCode == form.CouponCode, ct))
				Add(nameof(form.CouponCode), "這個優惠碼已經有其他優惠券在用");
			return errors;
		}

		/// <summary>期間要在活動期間內。沒有改到活動和期間時不檢查，舊資料才能停用或改數量</summary>
		private static void CheckPeriod(CouponEditDto form, MktCoupon? original, MktCampaign? campaign, Action<string, string> add)
		{
			if (form.EndDate <= form.StartDate) add(nameof(form.EndDate), "結束時間要晚於開始時間");
			if (campaign == null)
			{
				add(nameof(form.CampaignId), "這個活動已經被刪除，請換一個");
				return;
			}

			var moved = original?.CampaignId != campaign.CampaignId;
			// 結束日當天整天都算活動期間
			var closed = campaign.EndDate?.DayAfter();
			if (moved && (!campaign.IsActive || closed <= TaiwanTime.Now))
			{
				add(nameof(form.CampaignId), "這個活動已經停用或結束，請換一個");
				return;
			}
			if (!moved && form.StartDate == original!.StartDate && form.EndDate == original.EndDate) return;

			if (form.StartDate < campaign.StartDate || form.StartDate >= closed) add(nameof(form.StartDate), "要在活動期間內");
			if (closed != null && form.EndDate == null) add(nameof(form.EndDate), $"活動到 {campaign.EndDate:yyyy/MM/dd} 結束，請填結束時間");
			else if (form.EndDate >= closed) add(nameof(form.EndDate), $"不能晚於活動結束日 {campaign.EndDate:yyyy/MM/dd}");
		}

		public async Task DeleteAsync(int id, CancellationToken ct = default)
		{
			try
			{
				if (await _db.MktCoupons.Where(c => c.CouponId == id).ExecuteDeleteAsync(ct) == 0) throw new UserFacingException(NotFound);
			}
			catch (Exception ex) when (SqlErrors.IsForeignKey(ex))
			{
				throw new UserFacingException(InUse);
			}
		}

		#endregion

		#region 使用門檻

		public async Task<List<CouponRuleRowDto>> GetRulesAsync(CancellationToken ct = default)
			=> (await _db.MktCouponRules.AsNoTracking()
					.Select(r => new CouponRuleRowDto
					{
						RuleId = r.RuleId,
						Threshold = r.DefaultCondition,
						Description = r.Description,
						IsActive = r.IsActive,
						CouponCount = r.MktCoupons.Count
					})
					.ToListAsync(ct))
				.OrderByDescending(r => r.IsActive).ThenBy(r => Amount(r.Threshold)).ThenBy(r => r.RuleId).ToList();

		public async Task<CouponRuleEditDto?> GetRuleFormAsync(int? id, CancellationToken ct = default)
		{
			if (id == null) return new CouponRuleEditDto();
			var rule = await _db.MktCouponRules.AsNoTracking()
				.Where(r => r.RuleId == id)
				.Select(r => new { r.RuleId, r.DefaultCondition, r.Description, r.IsActive, r.MktCoupons.Count })
				.FirstOrDefaultAsync(ct);
			return rule == null ? null : new CouponRuleEditDto
			{
				RuleId = rule.RuleId,
				Threshold = decimal.TryParse(rule.DefaultCondition, out var amount) ? (int)amount : null,
				Description = rule.Description,
				IsActive = rule.IsActive,
				CouponCount = rule.Count,
				Version = VersionOf(rule.DefaultCondition, rule.Description, rule.IsActive)
			};
		}

		private static string VersionOf(string? condition, string? description, bool isActive) => ContentVersion.Of(condition, description, isActive);

		public async Task SaveRuleAsync(CouponRuleEditDto form, int userId, CancellationToken ct = default)
		{
			await using var transaction = await _db.Database.BeginTransactionAsync(ct);
			MktCouponRule rule;
			if (form.RuleId == 0)
			{
				rule = new MktCouponRule { CouponType = MktCodes.CouponRuleType, Creator = userId, CreatedDate = TaiwanTime.Now };
				_db.MktCouponRules.Add(rule);
			}
			else
			{
				// 鎖住這一列再比版本，兩個人同時存檔時後面的會看到前面改過了
				rule = await _db.MktCouponRules.FromSql($"SELECT * FROM MKT_CouponRule WITH (UPDLOCK) WHERE RuleId = {form.RuleId}").FirstOrDefaultAsync(ct)
					?? throw new UserFacingException("找不到這個使用門檻，請重新整理");
				if (form.Version != VersionOf(rule.DefaultCondition, rule.Description, rule.IsActive))
					throw new UserFacingException("這個使用門檻剛被別人修改過，請重新打開再修改");
			}
			rule.DefaultCondition = form.Threshold!.Value.ToString(CultureInfo.InvariantCulture);
			rule.Description = string.IsNullOrWhiteSpace(form.Description) ? null : form.Description.Trim();
			rule.IsActive = form.IsActive;
			await _db.SaveChangesAsync(ct);
			await transaction.CommitAsync(ct);
		}

		#endregion
	}
}
