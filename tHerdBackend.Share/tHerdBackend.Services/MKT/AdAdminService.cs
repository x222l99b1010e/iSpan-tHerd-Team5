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
	public class AdAdminService : IAdAdminService
	{
		private const string NotFound = "找不到這則廣告，可能已經被刪除，請重新整理";
		private const string InUse = "這則廣告已經有曝光紀錄或版位設定，不能刪除。不要顯示的廣告請改用停用";

		/// <summary>沒有連結時存這個值（資料庫不能空白），前台按了不會換頁</summary>
		private const string NoLink = "#";

		private readonly tHerdDBContext _db;

		public AdAdminService(tHerdDBContext db) => _db = db;

		#region 查詢

		private static IQueryable<AdRowDto> Rows(IQueryable<MktAd> ads)
			=> ads.AsNoTracking().Select(a => new AdRowDto
			{
				Id = a.AdId,
				Name = a.Title,
				Enabled = a.IsActive && a.Status == MktCodes.AdActive,
				StartDate = a.StartDate,
				EndDate = a.EndDate,
				Type = a.AdType,
				ImageUrl = a.Img.FileUrl,
				// 只有輪播有按鈕，其他種類存的連結前台不會用
				Link = a.AdType != AdTypes.Carousel || a.ButtonLink == NoLink ? null : a.ButtonLink
			});

		public async Task<(int Total, int Filtered, List<AdRowDto> Rows, Dictionary<string, int> Counts)> GetListAsync(MktFilter filter, ListQuery list, CancellationToken ct = default)
		{
			IQueryable<MktAd> ads = _db.MktAds;
			var total = await ads.CountAsync(ct);
			var keyword = filter.Keyword?.Trim();
			if (!string.IsNullOrEmpty(keyword)) ads = ads.Where(a => a.Title.Contains(keyword) || a.Content.Contains(keyword));

			return await Rows(ads).ToPageAsync(total, filter.Tab, list,
				rows => list.SortBy == "type" ? rows.Sort(r => r.Type, list.Descending) : null, ct);
		}

		public Task<List<MktEventDto>> GetEventsAsync(DateTime from, DateTime to, CancellationToken ct = default)
			=> Rows(_db.MktAds).ToEventsAsync(from, to, ct);

		public async Task<AdFormDto?> GetFormAsync(int? id, CancellationToken ct = default)
		{
			if (id == null) return new AdFormDto { StartDate = TaiwanTime.Today };
			return await _db.MktAds.AsNoTracking()
				.Where(a => a.AdId == id)
				.Select(a => new AdFormDto
				{
					AdId = a.AdId,
					Version = (a.RevisedDate ?? a.CreatedDate).Ticks,
					AdType = a.AdType,
					Title = a.Title,
					Content = a.Content,
					ButtonText = a.ButtonText,
					ButtonLink = a.ButtonLink == NoLink ? null : a.ButtonLink,
					StartDate = a.StartDate,
					EndDate = a.EndDate,
					ImgId = a.ImgId,
					ImageUrl = a.Img.FileUrl,
					IsActive = a.IsActive && a.Status == MktCodes.AdActive,
					Audit = new AuditInfoDto
					{
						CreatorId = a.Creator,
						CreatorName = _db.AspNetUsers.Where(u => u.UserNumberId == a.Creator).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
						CreatedDate = a.CreatedDate,
						ReviserId = a.Reviser,
						ReviserName = _db.AspNetUsers.Where(u => u.UserNumberId == a.Reviser).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
						RevisedDate = a.RevisedDate
					}
				})
				.FirstOrDefaultAsync(ct);
		}

		#endregion

		#region 存檔

		public Task<(string Message, List<FieldError> Errors)> SaveAsync(AdEditDto form, int userId, CancellationToken ct = default)
			=> _db.InTransactionAsync(async () =>
			{
				var now = TaiwanTime.Now;
				MktAd? ad = null;
				if (form.AdId != 0)
				{
					ad = await _db.MktAds.FromSql($"SELECT * FROM MKT_Ad WITH (UPDLOCK) WHERE AdId = {form.AdId}").FirstOrDefaultAsync(ct)
						?? throw new UserFacingException(NotFound);
					if ((ad.RevisedDate ?? ad.CreatedDate).Ticks != form.Version)
						throw new UserFacingException(UserFacingException.ChangedByOthers);
					form.AdType = ad.AdType;
				}

				var errors = await CheckAsync(form, ad, ct);
				if (errors.Count > 0) return ("", errors);

				if (ad == null)
				{
					ad = new MktAd { AdType = form.AdType, ButtonText = "", ButtonLink = NoLink, Creator = userId, CreatedDate = now };
					_db.MktAds.Add(ad);
				}
				else
				{
					ad.Reviser = userId;
					ad.RevisedDate = now;
				}

				// 每一種廣告只寫自己用得到的欄位，其他維持原值
				ad.Title = form.Title.Trim();
				if (AdTypes.HasImage(ad.AdType)) ad.ImgId = form.ImgId;
				if (ad.AdType != AdTypes.Popup) ad.Content = string.IsNullOrWhiteSpace(form.Content) ? null : form.Content.Trim();
				if (ad.AdType == AdTypes.Carousel)
				{
					ad.ButtonText = form.ButtonText!.Trim();
					ad.ButtonLink = string.IsNullOrWhiteSpace(form.ButtonLink) ? NoLink : form.ButtonLink.Trim();
				}
				ad.StartDate = form.StartDate!.Value.Date;
				ad.EndDate = form.EndDate?.Date;
				ad.IsActive = form.IsActive;
				ad.Status = MktCodes.AdStatus(form.IsActive);
				await _db.SaveChangesAsync(ct);
				return ($"廣告「{ad.Title}」已儲存", errors);
			}, ct);

		private async Task<List<FieldError>> CheckAsync(AdEditDto form, MktAd? original, CancellationToken ct)
		{
			var errors = new List<FieldError>();
			if (original == null && !AdTypes.All.Any(t => t.Value == form.AdType)) errors.Add(new FieldError(nameof(form.AdType), "請選擇廣告種類"));
			if (form.EndDate < form.StartDate) errors.Add(new FieldError(nameof(form.EndDate), "結束日期不能早於開始日期"));

			if (form.AdType == AdTypes.Carousel)
			{
				if (string.IsNullOrWhiteSpace(form.ButtonText)) errors.Add(new FieldError(nameof(form.ButtonText), "請填按鈕文字，前台一定會顯示按鈕"));
				if (!string.IsNullOrWhiteSpace(form.ButtonLink) && !SafeLink.IsAllowed(form.ButtonLink.Trim()))
					errors.Add(new FieldError(nameof(form.ButtonLink), "請填站內路徑（例如 /products）或 http://、https:// 開頭的網址"));
			}

			if (AdTypes.HasImage(form.AdType) && (form.ImgId == null || form.ImgId != original?.ImgId))
			{
				var isImage = form.ImgId != null
					&& await _db.SysAssetFiles.AnyAsync(f => f.FileId == form.ImgId && !f.IsDeleted && f.MimeType.StartsWith("image/"), ct);
				if (!isImage) errors.Add(new FieldError(nameof(form.ImgId), form.ImgId == null ? "請選擇圖片" : "這個檔案不是圖片，或已經從系統檔案刪除，請換一張"));
			}
			return errors;
		}

		public async Task DeleteAsync(int id, CancellationToken ct = default)
		{
			try
			{
				if (await _db.MktAds.Where(a => a.AdId == id).ExecuteDeleteAsync(ct) == 0) throw new UserFacingException(NotFound);
			}
			catch (Exception ex) when (SqlErrors.IsForeignKey(ex))
			{
				throw new UserFacingException(InUse);
			}
		}

		#endregion
	}
}
