using tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels;
using tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels.Enums;
using tHerdBackend.Infra.Models;
using Microsoft.EntityFrameworkCore;

// ================================
// Services/ScheduleService.cs
// ================================
namespace tHerdBackend.CNT.Rcl.Areas.CNT.Services
{
	public class ScheduleService
	{
		private readonly tHerdDBContext _db;
		private readonly ScheduleValidator _validator;

		public ScheduleService(tHerdDBContext db)
		{
			_db = db;
			_validator = new ScheduleValidator(db);
		}

		/// <summary>
		/// 新增或更新排程（Upsert）
		/// </summary>
		public bool TryUpsert(PageEditVM model, out string errorMsg)
		{
			errorMsg = string.Empty;

			// 1. 驗證
			if (!_validator.ValidateSchedule(model, out errorMsg))
				return false;

			// 2. ClearAll 特例：清空排程
			if (model.ActionType == ActionType.ClearAllSchedules)
			{
				var all = _db.CntSchedules.Where(s => s.PageId == model.PageId);
				_db.CntSchedules.RemoveRange(all);
				_db.SaveChanges();
				return true;
			}

			// 3. 一般 Upsert
			var actCode = ((int)model.ActionType!.Value).ToString();
			var existing = _db.CntSchedules
							  .FirstOrDefault(s => s.PageId == model.PageId && s.ActionType == actCode);

			if (existing != null)
			{
				existing.ScheduledDate = model.ScheduledDate!.Value;
				existing.Status = ((int)ScheduleStatus.Pending).ToString();
			}
			else
			{
				_db.CntSchedules.Add(new CntSchedule
				{
					PageId = model.PageId,
					ActionType = actCode,
					ScheduledDate = model.ScheduledDate!.Value,
					Status = ((int)ScheduleStatus.Pending).ToString()
				});
			}

			_db.SaveChanges();
			return true;
		}

		/// <summary>
		/// 修改既有的單一排程（依排程編號）：可以改動作與時間，狀態回到待執行。
		/// 已執行或執行中的排程不能改；同一篇文章同一個動作只能有一筆（失敗的不算）。
		/// </summary>
		public bool TryUpdate(int scheduleId, ActionType actionType, DateTime scheduledDate, out string errorMsg)
		{
			errorMsg = string.Empty;

			var schedule = _db.CntSchedules.FirstOrDefault(s => s.ScheduleId == scheduleId);
			if (schedule == null)
			{
				errorMsg = "找不到指定的排程。";
				return false;
			}

			var done = ((int)ScheduleStatus.Done).ToString();
			var processing = ((int)ScheduleStatus.Processing).ToString();
			if (schedule.Status == done || schedule.Status == processing)
			{
				errorMsg = "這筆排程已經執行或正在執行，不能修改，請另外新增排程。";
				return false;
			}

			if (actionType == ActionType.ClearAllSchedules || !Enum.IsDefined(typeof(ActionType), actionType))
			{
				errorMsg = "排程動作不正確";
				return false;
			}

			var candidate = new PageEditVM { PageId = schedule.PageId, ActionType = actionType, ScheduledDate = scheduledDate };
			if (!_validator.ValidateSchedule(candidate, out errorMsg, excludeScheduleId: scheduleId))
				return false;

			var code = ((int)actionType).ToString();
			var failed = ((int)ScheduleStatus.Failed).ToString();
			if (_db.CntSchedules.Any(s => s.PageId == schedule.PageId && s.ScheduleId != scheduleId
										  && s.ActionType == code && s.Status != failed))
			{
				errorMsg = $"這篇文章已經有「{actionType.GetDisplayName()}」排程，請直接修改那一筆";
				return false;
			}

			schedule.ActionType = code;
			schedule.ScheduledDate = scheduledDate;
			schedule.Status = ((int)ScheduleStatus.Pending).ToString();
			_db.SaveChanges();
			return true;
		}

		/// <summary>
		/// 清空指定文章的所有排程
		/// （文章軟刪除時可直接呼叫）
		/// </summary>
		public void ClearAll(int pageId)
		{
			var all = _db.CntSchedules.Where(s => s.PageId == pageId);
			_db.CntSchedules.RemoveRange(all);
			_db.SaveChanges();
		}

		/// <summary>
		/// 永久刪除單一排程
		/// </summary>
		public bool DeleteSchedule(int scheduleId, out string errorMsg)
		{
			errorMsg = string.Empty;

			var schedule = _db.CntSchedules.Find(scheduleId);
			if (schedule == null)
			{
				errorMsg = "找不到指定的排程。";
				return false;
			}

			_db.CntSchedules.Remove(schedule);
			_db.SaveChanges();
			return true;
		}
	}
}
