namespace Visor.Service.Services;

public static class VisorLogger
{
    private static readonly object Sync = new();
    private static readonly string LogDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "VisorByRuansilva1973");

    public static string GetLogPath(string fileName)
    {
        Directory.CreateDirectory(LogDir);
        return Path.Combine(LogDir, fileName);
    }

    public static void Write(string fileName, string level, string message)
    {
        try
        {
            var path = GetLogPath(fileName);
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
            lock (Sync)
            {
                File.AppendAllText(path, line);
            }
        }
        catch { }
    }
}
