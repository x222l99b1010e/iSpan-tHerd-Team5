using tHerdBackend.Core.Utilities;

namespace tHerdBackend.Core.Exceptions
{
    /// <summary>把例外寫進執行目錄的 ErrorLog_日期.log（前台商品 API 使用）</summary>
    public static class ErrorHandler
    {
        public static void HandleErrorMsg(Exception ex)
        {
            var now = TaiwanTime.Now;
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"ErrorLog_{now:yyyy-MM-dd}.log");
            try
            {
                File.AppendAllText(path, $"{now:yyyy-MM-dd HH:mm:ss} {ex}\n\n");
            }
            catch (IOException)
            {
                // 記錄檔被占用時不影響原本的流程，呼叫端仍會把例外丟出去
            }
        }
    }
}
