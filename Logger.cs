namespace RagnarokAutoClicker;

public static class Logger
{
    private static readonly string _path = Path.Combine(
        AppContext.BaseDirectory, "macro_log.txt");

    private static readonly object _lock = new();

    static Logger()
    {
        // Start fresh each run
        try { File.WriteAllText(_path, $"=== Session started {DateTime.Now:yyyy-MM-dd HH:mm:ss} ==={Environment.NewLine}"); }
        catch { }
    }

    public static void Log(string msg)
    {
        string line = $"{DateTime.Now:HH:mm:ss.fff}  {msg}";
        lock (_lock)
        {
            try { File.AppendAllText(_path, line + Environment.NewLine); }
            catch { }
        }
    }

    public static string FilePath => _path;
}
