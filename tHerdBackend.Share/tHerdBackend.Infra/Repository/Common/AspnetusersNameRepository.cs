using Dapper;
using tHerdBackend.Core.DTOs.Common;
using tHerdBackend.Infra.DBSetting;
using tHerdBackend.Infra.Helpers;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Repository.Common
{
    /// <summary>
    /// 查詢使用者名稱清單
    /// </summary>
    public class AspnetusersNameRepository
    {
        private readonly ISqlConnectionFactory _factory;     // Dapper
        private readonly tHerdDBContext _db;                 // EF

        public AspnetusersNameRepository(ISqlConnectionFactory factory, tHerdDBContext db)
        {
            _factory = factory;
            _db = db;
        }

        /// <summary>
        /// 查詢指定使用者的名稱（只查需要的編號，不載入全部使用者）
        /// </summary>
        /// <param name="userNumberIds">使用者編號</param>
        /// <param name="ct"></param>
        /// <returns></returns>
        public async Task<IEnumerable<UserNameInfoDto>> GetUserNamesAsync(IEnumerable<int> userNumberIds, CancellationToken ct = default)
        {
            var ids = (userNumberIds ?? Enumerable.Empty<int>()).Where(id => id > 0).Distinct().ToList();
            if (ids.Count == 0)
                return Enumerable.Empty<UserNameInfoDto>();

            string sql = @"select UserNumberId, LastName, FirstName from aspnetusers where UserNumberId in @Ids;";

            var (conn, tx, needDispose) = await DbConnectionHelper.GetConnectionAsync(_db, _factory, ct);
            try
            {
                var cmd = new CommandDefinition(sql, new { Ids = ids }, tx, cancellationToken: ct);
                return await conn.QueryAsync<UserNameInfoDto>(cmd);
            }
            finally
            {
                if (needDispose) conn.Dispose();
            }
        }
    }
}
