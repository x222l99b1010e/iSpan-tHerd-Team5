using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using tHerdBackend.Core.DTOs.MKT;
using tHerdBackend.Core.Interfaces.MKT;
using tHerdBackend.Infra.Repository.MKT;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Services.MKT
{
    public class MktGameRecordService : IMktGameRecordService
    {
        private readonly MktGameRecordRepository _repo;

        public MktGameRecordService(MktGameRecordRepository repo)
        {
            _repo = repo;
        }

        // 翻牌遊戲最高 10 分，每分折 10 元（和前台 MemoryGame.vue 一致）
        private const int MaxScore = 10;
        private const int CouponAmountPerScore = 10;

        // 「今天」用台灣日期，避免台灣早上 8 點前玩被記成前一天
        private static DateTime TaiwanToday()
            => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Taipei Standard Time").Date;

        public async Task<MktGameRecordDto?> GetTodayRecordAsync(int userNumberId)
        {
            var record = await _repo.GetTodayRecordAsync(userNumberId, TaiwanToday());
            if (record == null) return null;

            return new MktGameRecordDto
            {
                UserNumberId = record.UserNumberId,
                Score = record.Score,
                CouponAmount = record.CouponAmount,
                PlayedDate = record.PlayedDate.ToDateTime(TimeOnly.MinValue),
                CreatedDate = record.CreatedDate
            };
        }

        // dto 只採用 UserNumberId（呼叫端從登入資訊帶入）與 Score；日期與獎勵金額由後端決定
        public async Task<MktGameRecordDto> CreateRecordAsync(MktGameRecordDto dto)
        {
            if (dto.Score < 0 || dto.Score > MaxScore)
                throw new InvalidOperationException($"分數必須在 0～{MaxScore} 之間");

            var today = TaiwanToday();
            var existing = await _repo.GetTodayRecordAsync(dto.UserNumberId, today);
            if (existing != null)
                throw new InvalidOperationException("今日已玩過遊戲");

            // 建立新紀錄
            var record = new MktGameRecord
            {
                UserNumberId = dto.UserNumberId,
                Score = dto.Score,
                CouponAmount = dto.Score * CouponAmountPerScore,
                PlayedDate = DateOnly.FromDateTime(today),
                CreatedDate = DateTime.Now
            };

            MktGameRecord saved;
            try
            {
                saved = await _repo.AddRecordAsync(record);
            }
            catch (Microsoft.EntityFrameworkCore.DbUpdateException)
            {
                // 同時送出兩次時，會員＋日期的唯一索引擋下第二筆
                throw new InvalidOperationException("今日已玩過遊戲");
            }

            return new MktGameRecordDto
            {
                UserNumberId = saved.UserNumberId,
                Score = saved.Score,
                CouponAmount = saved.CouponAmount,
                PlayedDate = saved.PlayedDate.ToDateTime(TimeOnly.MinValue),
                CreatedDate = saved.CreatedDate
            };
        }
    }
}
