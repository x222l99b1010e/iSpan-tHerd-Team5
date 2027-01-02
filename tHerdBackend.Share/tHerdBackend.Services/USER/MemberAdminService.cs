using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	public class MemberAdminService : IMemberAdminService
	{
		private readonly tHerdDBContext _db;
		private readonly ApplicationDbContext _app;
		private readonly UserManager<ApplicationUser> _users;
		private readonly AccountEditor _editor;
		private readonly AccountMailer _mailer;
		private readonly MemberRankService _ranks;
		private readonly ICurrentUser _me;

		public MemberAdminService(tHerdDBContext db, ApplicationDbContext app, UserManager<ApplicationUser> users, AccountEditor editor,
			AccountMailer mailer, MemberRankService ranks, ICurrentUser me)
		{
			_db = db;
			_app = app;
			_users = users;
			_editor = editor;
			_mailer = mailer;
			_ranks = ranks;
			_me = me;
		}

		public async Task<(int Total, int Filtered, List<AccountRowDto> Rows)> GetListAsync(ListQuery list, CancellationToken ct = default)
		{
			var members = _db.AspNetUsers.AsNoTracking().Members();
			var total = await members.CountAsync(ct);
			members = members.Search(list.Keyword);
			var filtered = await members.CountAsync(ct);

			var blocks = _db.UserBlockHistories.AsNoTracking().InEffect();
			var sorted = list.SortBy == "isBlocked"
				? members.Sort(u => blocks.Any(b => b.UserNumberId == u.UserNumberId), list.Descending)
				: members.SortBy(list);
			var rows = await sorted.ToRowsAsync(list, ct);

			var numbers = rows.ConvertAll(r => r.UserNumberId);
			var blocked = await blocks.Where(b => numbers.Contains(b.UserNumberId)).Select(b => b.UserNumberId).ToListAsync(ct);
			foreach (var row in rows) row.IsBlocked = blocked.Contains(row.UserNumberId);
			return (total, filtered, rows);
		}

		public async Task<MemberEditDto?> GetFormAsync(string? id, CancellationToken ct = default)
		{
			var form = new MemberEditDto();
			if (string.IsNullOrEmpty(id)) return form;

			var user = await _db.AspNetUsers.AsNoTracking().Members().FirstOrDefaultAsync(u => u.Id == id, ct);
			if (user == null) return null;
			form.Fill(user);
			var rank = await _ranks.GetMineAsync(user.UserNumberId, ct);
			form.RankName = rank.Levels.Find(l => l.RankId == rank.RankId)!.Name;
			form.RankExpireDate = rank.ExpireDate;
			form.RankSpent = rank.Spent;
			form.RankHistory = await _ranks.GetHistoryAsync(user.UserNumberId, ct);
			form.TwoFactorEnabled = user.TwoFactorEnabled;
			form.TwoFactorResets = await TwoFactorResetsAsync(user.UserNumberId, ct);

			// 還沒開始的紀錄也帶出來，勾選狀態才不會在存檔時把預定的紀錄結束掉
			if (await CurrentBlockAsync(_db.UserBlockHistories.AsNoTracking(), user.UserNumberId, ct) is { } block)
			{
				form.IsBlacklisted = true;
				form.BlockReason = block.Reason;
				form.BlockScope = block.Scope;
				form.BlockStartDate = block.StartDate;
				form.BlockEndDate = block.EndDate;
			}
			return form;
		}

		public Task<string> CreateAsync(MemberEditDto form, CancellationToken ct = default)
			=> _editor.CreateAsync(form, RoleNames.Member, ct);

		public async Task UpdateAsync(MemberEditDto form, CancellationToken ct = default)
		{
			var user = await FindAsync(form.Id, ct);
			AccountEditor.EnsureVersion(user, form.Version);

			await _app.InTransactionAsync(_db, async () =>
			{
				var emailChanged = AccountEditor.Apply(user, form);
				var deactivated = AccountEditor.ApplyActive(user, form.IsActive);
				await _editor.SaveAsync(user, deactivated ? "修改詳細資料並停用" : "修改詳細資料");

				if (form.IsBlacklisted) await SaveBlockAsync(user.UserNumberId, form, ct);
				else await CloseBlocksAsync(user.UserNumberId, ct);
				await _db.SaveChangesAsync(ct);

				if (emailChanged) await _editor.ChangeLoginAsync(user, "member updated by admin");
				else if (deactivated) await _editor.SignOutAsync(user, "member updated by admin");
				return true;
			}, ct);
		}

		public async Task UpdateFieldAsync(string? id, string? field, string? value, CancellationToken ct = default)
		{
			var user = await FindAsync(id, ct);
			await _app.InTransactionAsync(async () =>
			{
				var emailChanged = AccountEditor.ApplyField(user, field, value);
				await _editor.SaveAsync(user, $"修改 {field}");
				if (emailChanged) await _editor.ChangeLoginAsync(user, "member updated by admin");
				return true;
			}, ct);
		}

		public Task SetActiveAsync(string? id, bool isActive, CancellationToken ct = default)
			=> _app.InTransactionAsync(async () =>
			{
				var user = await FindAsync(id, ct);
				var deactivated = AccountEditor.ApplyActive(user, isActive);
				await _editor.SaveAsync(user, isActive ? "啟用" : "停用");
				if (deactivated) await _editor.SignOutAsync(user, "member deactivated");
				return true;
			}, ct);

		public Task<string> ResetPasswordAsync(string? id, CancellationToken ct = default)
			=> _app.InTransactionAsync(async () => await _editor.ResetPasswordAsync(await FindAsync(id, ct)), ct);

		public async Task CloseTwoFactorAsync(string? id, string? reason, CancellationToken ct = default)
		{
			reason = reason?.Trim();
			if (string.IsNullOrEmpty(reason)) throw new UserFacingException("請寫下原因");
			if (reason.Length > MemberEditDto.MaxTwoFactorReasonLength) throw new UserFacingException($"原因最多 {MemberEditDto.MaxTwoFactorReasonLength} 字");
			var user = await FindAsync(id, ct);
			if (!user.TwoFactorEnabled) throw new UserFacingException("這位會員沒有啟用兩步驟驗證");

			await _app.InTransactionAsync(_db, async () =>
			{
				await _editor.CloseTwoFactorAsync(user);
				_db.UserTwoFactorResetHistories.Add(new UserTwoFactorResetHistory
				{
					UserNumberId = user.UserNumberId,
					Reason = reason,
					Creator = _me.UserNumberId,
					CreatedDate = TaiwanTime.Now
				});
				await _db.SaveChangesAsync(ct);
				return true;
			}, ct);
			_mailer.Notify(user, "兩步驟驗證已經關閉", "客服已經依照您的要求，關閉您帳號的兩步驟驗證，並登出所有裝置。現在用密碼或 Google 就能登入，建議登入後重新設定。");
		}

		private async Task<List<TwoFactorResetDto>> TwoFactorResetsAsync(int userNumberId, CancellationToken ct)
		{
			var rows = await _db.UserTwoFactorResetHistories.AsNoTracking()
				.Where(h => h.UserNumberId == userNumberId)
				.OrderByDescending(h => h.ResetHistoryId)
				.Select(h => new
				{
					h.CreatedDate,
					h.Creator,
					CreatorName = _db.AspNetUsers.Where(u => u.UserNumberId == h.Creator).Select(u => u.LastName + u.FirstName).FirstOrDefault(),
					h.Reason
				})
				.ToListAsync(ct);
			return rows.ConvertAll(h => new TwoFactorResetDto(h.CreatedDate, AuditInfoDto.Person(h.Creator, h.CreatorName), h.Reason));
		}

		private async Task<ApplicationUser> FindAsync(string? id, CancellationToken ct)
		{
			var isMember = !string.IsNullOrEmpty(id) && await _db.AspNetUsers.AsNoTracking().Members().AnyAsync(u => u.Id == id, ct);
			var user = (isMember ? await _users.FindByIdAsync(id!) : null)
				?? throw new UserFacingException("找不到這位會員，請重新整理");
			if (UserProfileRules.IsDeletedEmail(user.Email)) throw new UserFacingException("這位會員已經刪除帳戶，只能查看，不能修改");
			return user;
		}

		/// <summary>還沒結束的黑名單，一次只會編輯最新的那一筆</summary>
		private static Task<UserBlockHistory?> CurrentBlockAsync(IQueryable<UserBlockHistory> blocks, int userNumberId, CancellationToken ct)
			=> blocks.NotEnded()
				.Where(b => b.UserNumberId == userNumberId)
				.OrderByDescending(b => b.StartDate).ThenByDescending(b => b.BlockHistoryId)
				.FirstOrDefaultAsync(ct);

		private async Task SaveBlockAsync(int userNumberId, MemberEditDto form, CancellationToken ct)
		{
			var block = await CurrentBlockAsync(_db.UserBlockHistories, userNumberId, ct);
			if (block == null)
			{
				block = new UserBlockHistory { UserNumberId = userNumberId, Status = MemberBlocks.Active, Creator = _me.UserNumberId };
				_db.UserBlockHistories.Add(block);
			}
			else
			{
				block.Reviser = _me.UserNumberId;
			}
			block.Reason = form.BlockReason!.Trim();
			block.Scope = string.IsNullOrWhiteSpace(form.BlockScope) ? null : form.BlockScope.Trim();
			block.StartDate = form.BlockStartDate ?? MemberBlocks.Today;
			block.EndDate = form.BlockEndDate;
			block.RevisedDate = TaiwanTime.Now;
		}

		/// <summary>取消黑名單：到今天為止；還沒開始的結束日不能早於開始日，就停在開始日那天</summary>
		private async Task CloseBlocksAsync(int userNumberId, CancellationToken ct)
		{
			var today = MemberBlocks.Today;
			var active = await _db.UserBlockHistories
				.Where(b => b.UserNumberId == userNumberId && b.Status == MemberBlocks.Active)
				.ToListAsync(ct);
			foreach (var block in active)
			{
				var lastDay = block.StartDate > today ? block.StartDate : today;
				if (block.EndDate == null || block.EndDate > lastDay) block.EndDate = lastDay;
				block.Status = MemberBlocks.Closed;
				block.Reviser = _me.UserNumberId;
				block.RevisedDate = TaiwanTime.Now;
			}
		}
	}
}
