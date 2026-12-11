using System.Diagnostics;
using System.Text;

namespace JingJie.Core.Infrastructure;

public static class AppPaths
{
    private static readonly Lazy<string> ExecutablePathLazy = new(() =>
        Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? "");
    private static readonly Lazy<bool> PortableLazy = new(() =>
        File.Exists(Path.Combine(AppContext.BaseDirectory, "portable.flag")));

    public static string ExecutablePath => ExecutablePathLazy.Value;
    public static string ExecutableDirectory => Path.GetDirectoryName(ExecutablePath) ?? AppContext.BaseDirectory;
    public static bool IsPortable => PortableLazy.Value;

    public static string DataDirectory
    {
        get
        {
            if (IsPortable) return Path.Combine(ExecutableDirectory, "data");
            var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(baseDir, "JingJieToolbox");
        }
    }

    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");
    public static string LogDirectory => Path.Combine(DataDirectory, "logs");
    public static string BackupDirectory => Path.Combine(DataDirectory, "backups");
    public static string TempDirectory => Path.Combine(Path.GetTempPath(), "JingJieToolbox");

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(LogDirectory);
        Directory.CreateDirectory(BackupDirectory);
        Directory.CreateDirectory(TempDirectory);
    }

    public static string GetLogFile()
    {
        Directory.CreateDirectory(LogDirectory);
        return Path.Combine(LogDirectory, $"app-{DateTime.Now:yyyyMMdd}.log");
    }
}

public static class AppLogger
{
    private static readonly object Gate = new();

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex == null ? message : message + Environment.NewLine + ex);

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                File.AppendAllText(AppPaths.GetLogFile(),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}{Environment.NewLine}",
                    Encoding.UTF8);
            }
        }
        catch
        {
            // Logging must never break the application.
        }
    }
}
