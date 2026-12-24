using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.Abstractions;
using tHerdBackend.Core.Abstractions.Security;
using tHerdBackend.Core.DTOs.USER;
using tHerdBackend.Core.Exceptions;
using tHerdBackend.Core.Interfaces.USER;
using tHerdBackend.Core.Utilities;
using tHerdBackend.Core.Web_Datatables;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.USER
{
	public class MemberAdminService : IMemberAdminService
	{
		private const string BlockActive = "Active";
		private const string BlockClosed = "Closed";

		private readonly tHerdDBContext _db;
		private readonly ApplicationDbContext _app;
		private readonly UserManager<ApplicationUser> _users;
		private readonly AccountEditor _editor;
		private readonly MemberRankService _ranks;
		private readonly ICurrentUser _me;

		public MemberAdminService(tHerdDBContext db, ApplicationDbContext app, UserManager<ApplicationUser> users, AccountEditor editor, MemberRankService ranks, ICurrentUser me)
		{
			_db = db;
			_app = app;
			_users = users;
			_editor = editor;
			_ranks = ranks;
			_me = me;
		}

		public async Task<(int Total, int Filtered, List<AccountRowDto> Rows)> GetListAsync(ListQuery list, CancellationToken ct = default)
		{
			var members = _db.AspNetUsers.AsNoTracking().Members();
			var total = await members.CountAsync(ct);
			members = members.Search(list.Keyword);
			var filtered = await members.CountAsync(ct);

			// 黑名單只算今天生效中的紀錄；已結束或還沒開始的不算
			var today = Today();
			var blocks = OpenBlocks(_db.UserBlockHistories.AsNoTracking(), today).Where(b => b.StartDate <= today);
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

				if (emailChanged || deactivated) await _editor.SignOutAsync(user, "member updated by admin");
				return true;
			}, ct);
		}

		public async Task UpdateFieldAsync(string? id, string? field, string? value, CancellationToken ct = default)
		{
			var user = await FindAsync(id, ct);
			var emailChanged = AccountEditor.ApplyField(user, field, value);
			await _editor.SaveAsync(user, $"修改 {field}");
			if (emailChanged) await _editor.SignOutAsync(user, "member updated by admin");
		}

		public async Task SetActiveAsync(string? id, bool isActive, CancellationToken ct = default)
		{
			var user = await FindAsync(id, ct);
			var deactivated = AccountEditor.ApplyActive(user, isActive);
			await _editor.SaveAsync(user, isActive ? "啟用" : "停用");
			if (deactivated) await _editor.SignOutAsync(user, "member deactivated");
		}

		public async Task<string> ResetPasswordAsync(string? id, CancellationToken ct = default)
			=> await _editor.ResetPasswordAsync(await FindAsync(id, ct));

		private async Task<ApplicationUser> FindAsync(string? id, CancellationToken ct)
		{
			var isMember = !string.IsNullOrEmpty(id) && await _db.AspNetUsers.AsNoTracking().Members().AnyAsync(u => u.Id == id, ct);
			return (isMember ? await _users.FindByIdAsync(id!) : null)
				?? throw new UserFacingException("找不到這位會員，請重新整理");
		}

		// 黑名單的開始、結束日是台灣日期
		private static DateOnly Today() => DateOnly.FromDateTime(TaiwanTime.Today);

		/// <summary>還沒結束的黑名單紀錄（包含還沒開始的）</summary>
		private static IQueryable<UserBlockHistory> OpenBlocks(IQueryable<UserBlockHistory> blocks, DateOnly today)
			=> blocks.Where(b => b.Status == BlockActive && (b.EndDate == null || b.EndDate >= today));

		/// <summary>一次只會編輯最新的那一筆</summary>
		private static Task<UserBlockHistory?> CurrentBlockAsync(IQueryable<UserBlockHistory> blocks, int userNumberId, CancellationToken ct)
			=> OpenBlocks(blocks, Today())
				.Where(b => b.UserNumberId == userNumberId)
				.OrderByDescending(b => b.StartDate).ThenByDescending(b => b.BlockHistoryId)
				.FirstOrDefaultAsync(ct);

		private async Task SaveBlockAsync(int userNumberId, MemberEditDto form, CancellationToken ct)
		{
			var block = await CurrentBlockAsync(_db.UserBlockHistories, userNumberId, ct);
			if (block == null)
			{
				block = new UserBlockHistory { UserNumberId = userNumberId, Status = BlockActive, Creator = _me.UserNumberId };
				_db.UserBlockHistories.Add(block);
			}
			else
			{
				block.Reviser = _me.UserNumberId;
			}
			block.Reason = form.BlockReason!.Trim();
			block.Scope = string.IsNullOrWhiteSpace(form.BlockScope) ? null : form.BlockScope.Trim();
			block.StartDate = form.BlockStartDate ?? Today();
			block.EndDate = form.BlockEndDate;
			block.RevisedDate = TaiwanTime.Now;
		}

		/// <summary>取消黑名單：到今天為止；還沒開始的結束日不能早於開始日，就停在開始日那天</summary>
		private async Task CloseBlocksAsync(int userNumberId, CancellationToken ct)
		{
			var today = Today();
			var active = await _db.UserBlockHistories
				.Where(b => b.UserNumberId == userNumberId && b.Status == BlockActive)
				.ToListAsync(ct);
			foreach (var block in active)
			{
				var lastDay = block.StartDate > today ? block.StartDate : today;
				if (block.EndDate == null || block.EndDate > lastDay) block.EndDate = lastDay;
				block.Status = BlockClosed;
				block.Reviser = _me.UserNumberId;
				block.RevisedDate = TaiwanTime.Now;
			}
		}
	}
}
