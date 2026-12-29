using System.Data.Common;

namespace tHerdBackend.Infra.DBSetting
{
    public interface ISqlConnectionFactory
    {
        DbConnection Create();
    }
}
