using System.IO;

namespace Kashaf.Services;

public static class AppLogger
{
    private const long MaxLogBytes = 256 * 1024;
    private static readonly Lock LogLock = new();

    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Kashaf",
        "log.txt");

    public static void LogError(string context, Exception ex)
    {
        WriteLine($"[ERROR] {context}: {ex.GetType().Name}: {ex.Message}");
    }

    public static void LogInfo(string message)
    {
        WriteLine($"[INFO] {message}");
    }

    private static void WriteLine(string line)
    {
        try
        {
            lock (LogLock)
            {
                var dir = Path.GetDirectoryName(LogPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                if (File.Exists(LogPath) && new FileInfo(LogPath).Length >= MaxLogBytes)
                {
                    var oldPath = LogPath + ".old";
                    File.Move(LogPath, oldPath, overwrite: true);
                }

                var entry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {line}{Environment.NewLine}";
                File.AppendAllText(LogPath, entry);
            }
        }
        catch
        {
            // Never throw from logging.
        }
    }
}
