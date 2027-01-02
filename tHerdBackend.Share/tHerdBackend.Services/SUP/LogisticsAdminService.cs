using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.SUP.Logistics;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.SUP;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.SUP
{
	public class LogisticsAdminService : ILogisticsAdminService
	{
		private const string NotFound = "找不到這個物流商，可能已經被刪除，請重新整理";
		private const string RateNotFound = "找不到這段運費，可能已經被刪除，請重新整理";
		private const string InUse = "已經有訂單使用這個物流商，不能刪除。不再使用請改用停用";

		private readonly tHerdDBContext _db;

		public LogisticsAdminService(tHerdDBContext db) => _db = db;

		#region 物流商

		public async Task<(int Total, int Filtered, List<LogisticsRowDto> Rows)> GetListAsync(ListQuery list, CancellationToken ct = default)
		{
			var query = _db.SupLogistics.AsNoTracking();
			var total = await query.CountAsync(ct);

			if (list.Keyword is { } keyword)
				query = query.Where(l => l.LogisticsName.Contains(keyword) || l.ShippingMethod.Contains(keyword));
			var filtered = list.Keyword == null ? total : await query.CountAsync(ct);

			var ordered = list.SortBy switch
			{
				"logisticsName" => query.Sort(l => l.LogisticsName, list.Descending),
				"shippingMethod" => query.Sort(l => l.ShippingMethod, list.Descending),
				"isActive" => query.Sort(l => l.IsActive, list.Descending),
				"isCheckoutOption" => query.Sort(l => l.IsCheckoutOption, list.Descending),
				_ => query.Sort(l => l.LogisticsId, list.Descending)
			};

			var rows = await ordered.ThenBy(l => l.LogisticsId)
				.Skip(list.Start).Take(list.Length)
				.Select(l => new LogisticsRowDto
				{
					LogisticsId = l.LogisticsId,
					LogisticsName = l.LogisticsName,
					ShippingMethod = l.ShippingMethod,
					IsActive = l.IsActive,
					IsCheckoutOption = l.IsCheckoutOption,
					RateCount = l.SupLogisticsRates.Count(r => r.IsActive),
					AllRateCount = l.SupLogisticsRates.Count()
				})
				.ToListAsync(ct);

			return (total, filtered, rows);
		}

		public Task<LogisticsDetailsDto?> GetDetailsAsync(int id, CancellationToken ct = default)
			=> _db.SupLogistics.AsNoTracking()
				.Where(l => l.LogisticsId == id)
				.Select(l => new LogisticsDetailsDto
				{
					LogisticsId = l.LogisticsId,
					LogisticsName = l.LogisticsName,
					ShippingMethod = l.ShippingMethod,
					IsActive = l.IsActive,
					IsCheckoutOption = l.IsCheckoutOption,
					RateCount = l.SupLogisticsRates.Count(r => r.IsActive),
					AllRateCount = l.SupLogisticsRates.Count(),
					Audit = new AuditInfoDto
					{
						CreatorId = l.Creator,
						CreatorName = _db.AspNetUsers.Where(u => u.UserNumberId == l.Creator).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
						CreatedDate = l.CreatedDate,
						ReviserId = l.Reviser,
						ReviserName = _db.AspNetUsers.Where(u => u.UserNumberId == l.Reviser).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
						RevisedDate = l.RevisedDate
					}
				})
				.FirstOrDefaultAsync(ct);

		public async Task<LogisticsEditDto?> GetForEditAsync(int id, CancellationToken ct = default)
		{
			var logistics = await _db.SupLogistics.AsNoTracking().FirstOrDefaultAsync(l => l.LogisticsId == id, ct);
			return logistics == null ? null : new LogisticsEditDto
			{
				LogisticsId = logistics.LogisticsId,
				Version = (logistics.RevisedDate ?? logistics.CreatedDate).Ticks,
				LogisticsName = logistics.LogisticsName ?? "",
				ShippingMethod = logistics.ShippingMethod ?? "",
				IsCheckoutOption = logistics.IsCheckoutOption
			};
		}

		/// <summary>新增的物流商先停用：還沒有運費，前台選到會不能結帳</summary>
		public async Task SaveAsync(LogisticsEditDto form, int userId, CancellationToken ct = default)
		{
			var name = form.LogisticsName.Trim();
			var method = form.ShippingMethod.Trim();
			var now = TaiwanTime.Now;

			try
			{
				if (form.LogisticsId == 0)
				{
					_db.SupLogistics.Add(new SupLogistic
					{
						LogisticsName = name,
						ShippingMethod = method,
						IsActive = false,
						IsCheckoutOption = form.IsCheckoutOption,
						Creator = userId,
						CreatedDate = now
					});
					await _db.SaveChangesAsync(ct);
					return;
				}

				// 條件帶上打開表單時的異動時間：中間被別人改過就一筆都不會更新
				var version = new DateTime(form.Version);
				var updated = await _db.SupLogistics
					.Where(l => l.LogisticsId == form.LogisticsId && (l.RevisedDate ?? l.CreatedDate) == version)
					.ExecuteUpdateAsync(set => set
						.SetProperty(l => l.LogisticsName, name)
						.SetProperty(l => l.ShippingMethod, method)
						.SetProperty(l => l.IsCheckoutOption, form.IsCheckoutOption)
						.SetProperty(l => l.Reviser, userId)
						.SetProperty(l => l.RevisedDate, now), ct);
				if (updated > 0) return;
			}
			catch (Exception ex) when (SqlErrors.IsDuplicate(ex))
			{
				throw new UserFacingException($"「{name}」已經有「{method}」這個配送方式");
			}

			throw new UserFacingException(await _db.SupLogistics.AnyAsync(l => l.LogisticsId == form.LogisticsId, ct)
				? UserFacingException.ChangedByOthers
				: NotFound);
		}

		public async Task SetActiveAsync(int id, bool isActive, int userId, CancellationToken ct = default)
		{
			if (isActive && !await _db.SupLogisticsRates.AnyAsync(r => r.LogisticsId == id && r.IsActive, ct))
				throw new UserFacingException("還沒有可以用的運費區間，啟用後會員選了也不能結帳。請先設定運費");

			var now = TaiwanTime.Now;
			var updated = await _db.SupLogistics.Where(l => l.LogisticsId == id)
				.ExecuteUpdateAsync(set => set
					.SetProperty(l => l.IsActive, isActive)
					.SetProperty(l => l.Reviser, userId)
					.SetProperty(l => l.RevisedDate, now), ct);
			if (updated == 0) throw new UserFacingException(NotFound);
		}

		public async Task DeleteAsync(int id, CancellationToken ct = default)
		{
			if (await _db.SupLogisticsRates.AnyAsync(r => r.LogisticsId == id, ct))
				throw new UserFacingException("這個物流商還有運費區間，請先把區間刪除");
			try
			{
				if (await _db.SupLogistics.Where(l => l.LogisticsId == id).ExecuteDeleteAsync(ct) == 0)
					throw new UserFacingException(NotFound);
			}
			catch (Exception ex) when (SqlErrors.IsForeignKey(ex))
			{
				throw new UserFacingException(InUse);
			}
		}

		#endregion

		#region 運費區間

		public async Task<List<LogisticsRateRowDto>> GetRatesAsync(int logisticsId, CancellationToken ct = default)
		{
			var rates = await RatesOf(logisticsId).AsNoTracking().ToListAsync(ct);
			return rates.Select(rate => new LogisticsRateRowDto
			{
				LogisticsRateId = rate.LogisticsRateId,
				Range = Range(rate.WeightMin, rate.WeightMax),
				ShippingFee = rate.ShippingFee,
				IsActive = rate.IsActive,
				// 最後一段啟用中的停用或刪掉之後，任何重量都算不出運費
				DisableEffect = IsLastActive(rates, rate) ? NoneLeft : NotShipped(rate),
				DeleteEffect = IsLastActive(rates, rate) ? NoneLeft : DeleteEffect(rates, rate)
			}).ToList();
		}

		public async Task<LogisticsRateEditDto> NewRateAsync(int logisticsId, CancellationToken ct = default)
		{
			if (!await _db.SupLogistics.AnyAsync(l => l.LogisticsId == logisticsId, ct)) throw new UserFacingException(NotFound);

			// 最後一段沒有上限時，從那一段的下限開始切，不會動到前面的區間
			var last = await RatesOf(logisticsId).AsNoTracking().LastOrDefaultAsync(ct);
			return new LogisticsRateEditDto { LogisticsId = logisticsId, WeightMin = last?.WeightMax ?? last?.WeightMin ?? 0 };
		}

		public async Task<List<string>> PreviewRateAsync(LogisticsRateEditDto form, CancellationToken ct = default)
		{
			var rates = await RatesOf(form.LogisticsId).AsNoTracking().ToListAsync(ct);
			return FitInto(rates, form.WeightMin!.Value, form.WeightMax).Select(change => change.Text).ToList();
		}

		public async Task AddRateAsync(LogisticsRateEditDto form, int userId, CancellationToken ct = default)
		{
			await using var tx = await _db.Database.BeginTransactionAsync(ct);
			await LockAsync(form.LogisticsId, ct);

			var now = TaiwanTime.Now;
			var rates = await RatesOf(form.LogisticsId).ToListAsync(ct);
			foreach (var change in FitInto(rates, form.WeightMin!.Value, form.WeightMax))
			{
				if (change.Removed)
				{
					_db.SupLogisticsRates.Remove(change.Rate);
					continue;
				}
				(change.Rate.WeightMin, change.Rate.WeightMax) = (change.Min, change.Max);
				(change.Rate.Reviser, change.Rate.RevisedDate) = (userId, now);
				if (change.UpperPart is not { } upper) continue;
				_db.SupLogisticsRates.Add(new SupLogisticsRate
				{
					LogisticsId = change.Rate.LogisticsId,
					WeightMin = upper.Min,
					WeightMax = upper.Max,
					ShippingFee = change.Rate.ShippingFee,
					IsActive = change.Rate.IsActive,
					Reviser = userId,
					RevisedDate = now
				});
			}

			_db.SupLogisticsRates.Add(new SupLogisticsRate
			{
				LogisticsId = form.LogisticsId,
				WeightMin = form.WeightMin.Value,
				WeightMax = form.WeightMax,
				ShippingFee = form.ShippingFee!.Value,
				IsActive = true,
				Reviser = userId,
				RevisedDate = now
			});
			await _db.SaveChangesAsync(ct);
			await tx.CommitAsync(ct);
		}

		public async Task SetRateActiveAsync(int rateId, bool isActive, int userId, CancellationToken ct = default)
		{
			var now = TaiwanTime.Now;
			var updated = await _db.SupLogisticsRates.Where(r => r.LogisticsRateId == rateId)
				.ExecuteUpdateAsync(set => set
					.SetProperty(r => r.IsActive, isActive)
					.SetProperty(r => r.Reviser, userId)
					.SetProperty(r => r.RevisedDate, now), ct);
			if (updated == 0) throw new UserFacingException(RateNotFound);
		}

		public async Task DeleteRateAsync(int rateId, int userId, CancellationToken ct = default)
		{
			var logisticsId = await _db.SupLogisticsRates.Where(r => r.LogisticsRateId == rateId)
				.Select(r => (int?)r.LogisticsId).FirstOrDefaultAsync(ct)
				?? throw new UserFacingException(RateNotFound);

			await using var tx = await _db.Database.BeginTransactionAsync(ct);
			await LockAsync(logisticsId, ct);

			var rates = await RatesOf(logisticsId).ToListAsync(ct);
			var rate = rates.FirstOrDefault(r => r.LogisticsRateId == rateId) ?? throw new UserFacingException(RateNotFound);
			if (CloseGap(rates, rate) is { } neighbour)
				(neighbour.Reviser, neighbour.RevisedDate) = (userId, TaiwanTime.Now);
			_db.SupLogisticsRates.Remove(rate);

			await _db.SaveChangesAsync(ct);
			await tx.CommitAsync(ct);
		}

		private IOrderedQueryable<SupLogisticsRate> RatesOf(int logisticsId)
			=> _db.SupLogisticsRates.Where(r => r.LogisticsId == logisticsId).OrderBy(r => r.WeightMin).ThenBy(r => r.LogisticsRateId);

		// 同一家物流商的區間一次只讓一個人改，兩個人同時新增才不會切出重疊的區間
		private Task<int> LockAsync(int logisticsId, CancellationToken ct)
			=> _db.Database.ExecuteSqlInterpolatedAsync(
				$"SELECT LogisticsId FROM SUP_Logistics WITH (UPDLOCK, HOLDLOCK) WHERE LogisticsId = {logisticsId}", ct);

		private sealed record RateChange(SupLogisticsRate Rate, string Text)
		{
			public bool Removed { get; init; }
			public decimal Min { get; init; }
			public decimal? Max { get; init; }

			/// <summary>新區間落在原區間中間時，原區間切成兩段，這是後半段</summary>
			public (decimal Min, decimal? Max)? UpperPart { get; init; }
		}

		/// <summary>放進一段新區間時，現有區間要怎麼讓開：蓋住的刪掉、部分重疊的縮短、落在中間的切成兩段</summary>
		private static IEnumerable<RateChange> FitInto(List<SupLogisticsRate> rates, decimal min, decimal? max)
		{
			var top = max ?? decimal.MaxValue;
			foreach (var rate in rates)
			{
				var rateTop = rate.WeightMax ?? decimal.MaxValue;
				if (rateTop <= min || rate.WeightMin >= top) continue;

				var name = $"{Range(rate.WeightMin, rate.WeightMax)}（{rate.ShippingFee:0.##} 元）";
				if (min <= rate.WeightMin && top >= rateTop)
					yield return new RateChange(rate, $"{name}會被刪除") { Removed = true };
				else if (min <= rate.WeightMin)
					yield return new RateChange(rate, $"{name}會改成 {Range(top, rate.WeightMax)}") { Min = top, Max = rate.WeightMax };
				else if (top >= rateTop)
					yield return new RateChange(rate, $"{name}會改成 {Range(rate.WeightMin, min)}") { Min = rate.WeightMin, Max = min };
				else
					yield return new RateChange(rate, $"{name}會拆成 {Range(rate.WeightMin, min)} 和 {Range(top, rate.WeightMax)}")
					{
						Min = rate.WeightMin,
						Max = min,
						UpperPart = (top, rate.WeightMax)
					};
			}
		}

		/// <summary>刪掉一段之後，由前一段往上接；沒有前一段時由下一段往下接。回傳被改到的那一段</summary>
		private static SupLogisticsRate? CloseGap(List<SupLogisticsRate> rates, SupLogisticsRate removed)
		{
			var previous = rates.LastOrDefault(r => r != removed && r.WeightMax <= removed.WeightMin);
			var next = rates.FirstOrDefault(r => r != removed && r.WeightMin >= removed.WeightMax);
			if (previous != null)
			{
				previous.WeightMax = next?.WeightMin;
				return previous;
			}
			if (next != null) next.WeightMin = 0;
			return next;
		}

		private const string NoneLeft = "這家物流商就沒有啟用中的運費區間，任何訂單都不能選它";

		private static bool IsLastActive(List<SupLogisticsRate> rates, SupLogisticsRate rate)
			=> rate.IsActive && rates.Count(r => r.IsActive) == 1;

		private static string NotShipped(SupLogisticsRate rate) => $"{Range(rate.WeightMin, rate.WeightMax)}的訂單不能選這家物流";

		/// <summary>刪掉這一段、由相鄰的區間接手之後，落在這個重量的訂單會改收多少</summary>
		private static string DeleteEffect(List<SupLogisticsRate> rates, SupLogisticsRate rate)
		{
			var left = rates.Select(r => new SupLogisticsRate
			{
				LogisticsRateId = r.LogisticsRateId,
				WeightMin = r.WeightMin,
				WeightMax = r.WeightMax,
				ShippingFee = r.ShippingFee,
				IsActive = r.IsActive
			}).ToList();
			var self = left.First(r => r.LogisticsRateId == rate.LogisticsRateId);
			CloseGap(left, self);
			left.Remove(self);

			var weight = rate.WeightMax ?? rate.WeightMin + 0.01m;
			if (ShippingRateDto.FeeFor(left.ToShippingRates(), weight) is not { } fee) return NotShipped(rate);
			var range = Range(rate.WeightMin, rate.WeightMax);
			if (rate.IsActive && fee == rate.ShippingFee) return $"{range}的訂單仍然收 {fee:0.##} 元";
			return $"{range}的訂單會改收 {fee:0.##} 元" + (rate.IsActive ? $"（目前 {rate.ShippingFee:0.##} 元）" : "");
		}

		private static string Range(decimal min, decimal? max)
			=> max == null ? $"超過 {min:0.##} 公斤" : $"{min:0.##}～{max:0.##} 公斤";

		#endregion
	}
}
