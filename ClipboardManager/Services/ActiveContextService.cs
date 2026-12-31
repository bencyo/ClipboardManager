using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

namespace ClipboardManager.Services;

/// <summary>
/// Background service that polls the foreground window every 500ms and extracts
/// the current context string: URL for known browsers, window title for other apps.
/// Raises ContextChanged whenever the detected string changes.
/// </summary>
public sealed class ActiveContextService : IDisposable
{
    // ─── P/Invoke ────────────────────────────────────────────────────

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    // ─── Known browser process names ─────────────────────────────────

    private static readonly HashSet<string> BrowserProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "iexplore"
    };

    // ─── State ───────────────────────────────────────────────────────

    private readonly System.Timers.Timer _timer;
    private string _currentContext = string.Empty;
    private string _lastExternalContext = string.Empty;
    private bool _disposed;

    /// <summary>
    /// Subscribe on the UI thread using Dispatcher.Invoke if needed.
    /// </summary>
    public event EventHandler<string>? ContextChanged;

    /// <summary>
    /// Live context string (URL or window title of the current foreground window).
    /// Thread-safe read.
    /// </summary>
    public string CurrentContext => Volatile.Read(ref _currentContext);

    /// <summary>
    /// Last context detected when the foreground window was NOT Clipboard Manager.
    /// This is the value to use for matching — it reflects where the user was
    /// before opening the popup.
    /// Thread-safe read.
    /// </summary>
    public string LastExternalContext => Volatile.Read(ref _lastExternalContext);

    public ActiveContextService()
    {
        _timer = new System.Timers.Timer(500);
        _timer.Elapsed += OnTimerElapsed;
        _timer.AutoReset = true;
    }

    /// <summary>Starts polling the foreground window.</summary>
    public void Start() => _timer.Start();

    /// <summary>Stops polling without disposing the service.</summary>
    public void Stop() => _timer.Stop();

    // ─── Polling ─────────────────────────────────────────────────────

    private void OnTimerElapsed(object? sender, System.Timers.ElapsedEventArgs e)
    {
        try
        {
            var context = DetectCurrentContext();
            var previous = Volatile.Read(ref _currentContext);
            if (!string.Equals(context, previous, StringComparison.Ordinal))
            {
                Volatile.Write(ref _currentContext, context);
                ContextChanged?.Invoke(this, context);
            }

            // Keep track of the last context that was NOT Clipboard Manager itself,
            // so the popup can show where the user was before it opened.
            if (!IsOwnWindow())
            {
                Volatile.Write(ref _lastExternalContext, context);
            }
        }
        catch
        {
            // Swallow: polling errors must never crash the background timer.
        }
    }

    /// <summary>
    /// Returns true when the current foreground window belongs to this process.
    /// </summary>
    private static bool IsOwnWindow()
    {
        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return false;
            GetWindowThreadProcessId(hwnd, out uint pid);
            return pid == (uint)Environment.ProcessId;
        }
        catch
        {
            return false;
        }
    }

    private string DetectCurrentContext()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return string.Empty;

        var processName = GetProcessName(hwnd);

        if (BrowserProcessNames.Contains(processName))
        {
            var url = TryGetBrowserUrl(hwnd);
            if (!string.IsNullOrWhiteSpace(url))
                return url;
        }

        // Fallback: window title — works for any Win32/WPF/UWP app.
        return GetWindowTitle(hwnd);
    }

    /// <summary>
    /// Reads the URL from the browser address bar via UI Automation.
    /// Uses ClassName="OmniboxViewViews" which is stable and locale-independent
    /// across all Chromium-based browsers (Chrome, Edge, Brave, Opera, Vivaldi).
    /// Falls back to Firefox's AutomationId "urlbar-input".
    /// </summary>
    private static string TryGetBrowserUrl(IntPtr hwnd)
    {
        try
        {
            var rootElement = AutomationElement.FromHandle(hwnd);
            if (rootElement == null) return string.Empty;

            // ── Chromium: OmniboxViewViews is the stable class name of the address bar
            //    across all languages and all Chromium-based browsers.
            var omniboxCondition = new PropertyCondition(
                AutomationElement.ClassNameProperty, "OmniboxViewViews");

            var addressBar = rootElement.FindFirst(TreeScope.Descendants, omniboxCondition);

            if (addressBar != null
                && addressBar.TryGetCurrentPattern(ValuePattern.Pattern, out var pat)
                && pat is ValuePattern vp)
            {
                var url = vp.Current.Value;
                if (!string.IsNullOrWhiteSpace(url))
                    return url;
            }

            // ── Firefox: AutomationId "urlbar-input" is locale-independent
            var firefoxCondition = new PropertyCondition(
                AutomationElement.AutomationIdProperty, "urlbar-input");
            var firefoxBar = rootElement.FindFirst(TreeScope.Descendants, firefoxCondition);
            if (firefoxBar != null
                && firefoxBar.TryGetCurrentPattern(ValuePattern.Pattern, out var ffPat)
                && ffPat is ValuePattern ffVp)
            {
                return ffVp.Current.Value ?? string.Empty;
            }
        }
        catch
        {
            // UI Automation can throw if the window is closing or has elevated privileges.
        }

        return string.Empty;
    }

    private static string GetWindowTitle(IntPtr hwnd)
    {
        var sb = new StringBuilder(512);
        GetWindowText(hwnd, sb, sb.Capacity);
        return sb.ToString().Trim();
    }

    private static string GetProcessName(IntPtr hwnd)
    {
        try
        {
            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0) return string.Empty;
            using var proc = Process.GetProcessById((int)pid);
            return proc.ProcessName;
        }
        catch
        {
            return string.Empty;
        }
    }

    // ─── IDisposable ─────────────────────────────────────────────────

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _timer.Dispose();
    }
}
