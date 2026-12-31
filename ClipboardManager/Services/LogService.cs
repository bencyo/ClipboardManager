using System.Collections.Concurrent;
using System.IO;
using System.Runtime.CompilerServices;

namespace ClipboardManager.Services;

/// <summary>
/// Thread-safe file-based logging service.
/// Writes to a daily log file in %LocalAppData%\ClipboardManager\logs\.
/// Uses a background writer to avoid blocking the UI thread.
/// Flushes immediately on Fatal/Error to ensure crash info is captured.
/// </summary>
public static class LogService
{
    private static readonly string LogFolder;
    private static readonly ConcurrentQueue<string> _queue = new();
    private static readonly object _writeLock = new();
    private static readonly System.Threading.Timer _flushTimer;
    private static bool _initialized;

    static LogService()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        // The regression executable isolates its logs together with its temporary databases.
        LogFolder = AppContext.GetData("ClipboardManager.LogDirectory") as string ?? Path.Combine(appData, "ClipboardManager", "logs");
        Directory.CreateDirectory(LogFolder);

        // Flush queued messages every 2 seconds
        _flushTimer = new System.Threading.Timer(_ => FlushQueue(), null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2));
        _initialized = true;
    }

    public static string GetLogFolder() => LogFolder;

    // ─── Public API ──────────────────────────────────────────────────

    public static void Info(string message,
        [CallerMemberName] string caller = "",
        [CallerFilePath] string file = "")
    {
        Enqueue("INFO", message, caller, file);
    }

    public static void Warn(string message,
        [CallerMemberName] string caller = "",
        [CallerFilePath] string file = "")
    {
        Enqueue("WARN", message, caller, file);
    }

    public static void Error(string message, Exception? ex = null,
        [CallerMemberName] string caller = "",
        [CallerFilePath] string file = "")
    {
        var text = ex != null ? $"{message} | {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}" : message;
        Enqueue("ERROR", text, caller, file);
        // Flush immediately on errors
        FlushQueue();
    }

    public static void Fatal(string message, Exception? ex = null,
        [CallerMemberName] string caller = "",
        [CallerFilePath] string file = "")
    {
        var text = ex != null ? $"{message} | {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}" : message;
        Enqueue("FATAL", text, caller, file);
        // Flush immediately — this may be the last chance before crash
        FlushQueue();
    }

    // ─── Internal ────────────────────────────────────────────────────

    private static void Enqueue(string level, string message, string caller, string file)
    {
        if (!_initialized) return;

        var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
        var source = Path.GetFileNameWithoutExtension(file);
        var line = $"[{timestamp}] [{level}] [{source}.{caller}] {message}";
        _queue.Enqueue(line);
    }

    private static void FlushQueue()
    {
        if (_queue.IsEmpty) return;

        // Collect all pending messages
        var lines = new List<string>();
        while (_queue.TryDequeue(out var line))
        {
            lines.Add(line);
        }

        if (lines.Count == 0) return;

        lock (_writeLock)
        {
            try
            {
                var logFile = Path.Combine(LogFolder, $"clipboard_{DateTime.Now:yyyy-MM-dd}.log");
                File.AppendAllLines(logFile, lines);
            }
            catch
            {
                // If we can't write to the log, there's nothing we can do.
                // Avoid recursive exceptions.
            }
        }
    }

    /// <summary>
    /// Force flush all pending log entries. Call on application exit.
    /// </summary>
    public static void Shutdown()
    {
        _flushTimer.Dispose();
        FlushQueue();
    }

    /// <summary>
    /// Clean up old log files (older than 30 days).
    /// </summary>
    public static void CleanupOldLogs(int keepDays = 30)
    {
        try
        {
            var cutoff = DateTime.Now.AddDays(-keepDays);
            foreach (var file in Directory.GetFiles(LogFolder, "clipboard_*.log"))
            {
                var info = new FileInfo(file);
                if (info.LastWriteTime < cutoff)
                {
                    info.Delete();
                }
            }
        }
        catch
        {
            // Non-critical, ignore
        }
    }
}
