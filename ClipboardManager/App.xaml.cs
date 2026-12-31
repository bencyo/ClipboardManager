using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using ClipboardManager.Data;
using ClipboardManager.Helpers;
using ClipboardManager.Models;
using ClipboardManager.Services;
using ClipboardManager.ViewModels;
using ClipboardManager.Views;
using Application = System.Windows.Application;
namespace ClipboardManager;

public partial class App : Application
{
    private ClipboardDbContext? _factory;
    private ClipboardMonitorService? _monitor;
    private HotkeyService? _hotkeys;
    private ClipSearchService? _search;
    private SettingsService _settings = null!;
    private GroupService _groups = null!;
    private ActiveContextService? _context;
    private MainViewModel _main = null!;
    private ClipPopupWindow _popup = null!;
    private System.Windows.Forms.NotifyIcon? _tray;
    private Window? _messageWindow;
    private SettingsWindow? _settingsWindow;
    private GroupManagerWindow? _groupWindow;
    private DispatcherTimer? _maintenance;
    private bool _maintaining;
    private SingleInstanceGuard? _instance;
    private const string MutexName = "ClipboardManager_SingleInstance_B7F3A2E1";

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => LogService.Fatal("Unhandled application exception", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => { LogService.Error("Unobserved task", args.Exception.Flatten()); args.SetObserved(); };
        try
        {
            // Elevated child waits for its parent to release the single-instance mutex.
            var wait = e.Args.FirstOrDefault(a => a.StartsWith("--wait-for-process="));
            if (wait != null && int.TryParse(wait.Split('=')[1], out var pid) && pid != Environment.ProcessId)
            {
                try
                {
                    using var parent = Process.GetProcessById(pid);
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                    await parent.WaitForExitAsync(timeout.Token);
                }
                catch (ArgumentException) { }
            }
            _instance = new SingleInstanceGuard(MutexName);
            if (!_instance.IsOwner) { System.Windows.MessageBox.Show(LocalizationManager.Instance["App_AlreadyRunning"]); Shutdown(); return; }
            LogService.Info("Application starting."); LogService.CleanupOldLogs();
            ThemeManager.Initialize();
            _settings = new(); var settings = _settings.Load();
            LocalizationManager.Instance.SetLanguage(settings.Language);
            ThemeManager.CurrentTheme = Enum.Parse<ThemeManager.Theme>(settings.Theme);
            _factory = new();
            await Task.Run(_factory.Initialize);
            _search = new(_factory); _groups = new(_factory);
            await Task.Run(() => _search.EnforceRetention(settings));
            _monitor = new(_factory, settings); _hotkeys = new();
            _context = new(); _context.Start();
            _messageWindow = new Window { Width = 0, Height = 0, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false };
            _messageWindow.Show(); _messageWindow.Hide();
            var hwnd = new WindowInteropHelper(_messageWindow).Handle;
            _hotkeys.Initialize(hwnd);
            var registered = _hotkeys.RegisterShowPopupHotkey(settings.ShowPopupHotkey);
            _main = new(_search, _monitor, _groups, new ExportImportService(_factory), _settings, activeContext: _context);
            _main.SetFilterAutoResetSeconds(settings.FilterAutoResetSeconds);
            _popup = new(_main); _popup.ApplyPreviewSettings(settings);
            _hotkeys.ShowPopupRequested += (_, _) => _popup.ShowPopup();
            _monitor.ClipCaptured += (_, clip) =>
            {
                _main.OnClipCaptured(clip);
                if (_settings.Current.ShowNotifications && !clip.IsPassword)
                    Dispatcher.BeginInvoke(() => _tray?.ShowBalloonTip(1500, LocalizationManager.Instance["App_Title"], LocalizationManager.Instance["App_NewClipCaptured"], System.Windows.Forms.ToolTipIcon.Info));
            };
            _monitor.StatusChanged += (_, message) => Dispatcher.BeginInvoke(() =>
            {
                _main.StatusText = message;
                if (_tray != null)
                    _tray.Text = _monitor.IsPaused ? LocalizationManager.Instance["App_Paused"] : LocalizationManager.Instance["App_Title"];
            });
            _monitor.HistoryChanged += (_, _) => Dispatcher.BeginInvoke(_main.RefreshHistory);
            _monitor.Start(hwnd);
            SetupTray();
            try { _settings.SetStartWithWindows(settings.StartWithWindows); }
            catch (Exception ex)
            {
                LogService.Error("Avvio con Windows non applicato", ex);
                _tray?.ShowBalloonTip(5000, LocalizationManager.Instance["Settings_StartWithWindows"], LocalizationManager.Instance["App_StartWithWindowsFailed"], System.Windows.Forms.ToolTipIcon.Warning);
            }
            if (!registered)
                _tray?.ShowBalloonTip(5000, LocalizationManager.Instance["App_HotkeyUnavailableTitle"], LocalizationManager.Instance["App_HotkeyUnavailableMsg"], System.Windows.Forms.ToolTipIcon.Warning);
            _settings.Changed += (_, updated) =>
            {
                LocalizationManager.Instance.SetLanguage(updated.Language);
                _monitor.UpdateSettings(updated);
                _main.SetFilterAutoResetSeconds(updated.FilterAutoResetSeconds);
                _popup.ApplyPreviewSettings(updated);
                SetupTrayMenu();
                _ = MaintainAsync();
            };
            _maintenance = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            _maintenance.Tick += async (_, _) => await MaintainAsync(); _maintenance.Start();
            LogService.Info("Application initialized.");
        }
        catch (Exception ex)
        {
            LogService.Fatal("Startup failed", ex);
            System.Windows.MessageBox.Show(LocalizationManager.Instance.Format("App_StartupFailed", ex.Message), LocalizationManager.Instance["App_Title"], MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private async Task MaintainAsync()
    {
        if (_maintaining || _search == null) return;
        _maintaining = true;
        try
        {
            var settings = _settings.Load();
            var removed = await Task.Run(() => _search.EnforceRetention(settings));
            if (removed > 0) _main.RefreshHistory();
            if (_tray != null) _tray.Text = _monitor?.IsPaused == true ? LocalizationManager.Instance["App_Paused"] : LocalizationManager.Instance["App_Title"];
        }
        catch (Exception ex) { LogService.Error("Manutenzione archivio", ex); _main.StatusText = LocalizationManager.Instance["Tray_MaintenanceFailed"]; }
        finally { _maintaining = false; }
    }

    private void SetupTray()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
        _tray = new System.Windows.Forms.NotifyIcon
        {
            Icon = File.Exists(iconPath) ? new System.Drawing.Icon(iconPath) : System.Drawing.SystemIcons.Application,
            Text = LocalizationManager.Instance["App_Title"],
            Visible = true
        };
        SetupTrayMenu();
        _tray.DoubleClick += (_, _) => _popup.ShowPopup();
    }

    private void SetupTrayMenu()
    {
        if (_tray == null) return;
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add(LocalizationManager.Instance["Tray_ShowHistory"], null, (_, _) => _popup.ShowPopup());
        var pause = new System.Windows.Forms.ToolStripMenuItem(LocalizationManager.Instance["Tray_PauseCapture"]);
        foreach (var minutes in new[] { 5, 15, 60 })
        {
            var duration = minutes;
            pause.DropDownItems.Add(LocalizationManager.Instance.Format("Tray_PauseMinutes", minutes), null, (_, _) => _monitor?.Pause(TimeSpan.FromMinutes(duration)));
        }
        pause.DropDownItems.Add(LocalizationManager.Instance["Tray_PauseIndefinite"], null, (_, _) => _monitor?.Pause(null));
        pause.DropDownItems.Add(LocalizationManager.Instance["Tray_Resume"], null, (_, _) => _monitor?.Resume());
        menu.Items.Add(pause);
        menu.Items.Add("-");
        menu.Items.Add(LocalizationManager.Instance["Tray_ExportArchive"], null, async (_, _) => await _main.ExportToJsonCommand.ExecuteAsync(null));
        menu.Items.Add(LocalizationManager.Instance["Tray_ImportArchive"], null, async (_, _) => await _main.ImportFromJsonCommand.ExecuteAsync(null));
        menu.Items.Add(LocalizationManager.Instance["Tray_BackupSqlite"], null, async (_, _) => await _main.ExportDatabaseCommand.ExecuteAsync(null));
        menu.Items.Add(LocalizationManager.Instance["Tray_MergeSqlite"], null, async (_, _) => await _main.RestoreDatabaseCommand.ExecuteAsync(null));
        menu.Items.Add(LocalizationManager.Instance["Tray_IndexImages"], null, async (_, _) => await _main.IndexImagesCommand.ExecuteAsync(null));
        menu.Items.Add("-");
        menu.Items.Add(LocalizationManager.Instance["Tray_ArchiveStats"], null, async (_, _) => await _main.ArchiveStatsCommand.ExecuteAsync(null));
        menu.Items.Add(LocalizationManager.Instance["Tray_CompactArchive"], null, async (_, _) => await _main.CompactArchiveCommand.ExecuteAsync(null));
        menu.Items.Add(LocalizationManager.Instance["Tray_Groups"], null, (_, _) => ShowGroups());
        menu.Items.Add(LocalizationManager.Instance["Tray_Settings"], null, (_, _) => ShowSettings());
        menu.Items.Add(LocalizationManager.Instance["Tray_LogFolder"], null, (_, _) => Process.Start(new ProcessStartInfo("explorer.exe", LogService.GetLogFolder()) { UseShellExecute = true }));
        menu.Items.Add("-");
        menu.Items.Add(LocalizationManager.Instance["Tray_Exit"], null, (_, _) => Shutdown());
        _tray.ContextMenuStrip = menu;
        _tray.Text = _monitor?.IsPaused == true ? LocalizationManager.Instance["App_Paused"] : LocalizationManager.Instance["App_Title"];
    }

    private void ShowSettings()
    {
        if (_settingsWindow is { IsVisible: true }) { _settingsWindow.Activate(); return; }
        _settingsWindow = new(new SettingsViewModel(_settings, _hotkeys)); _settingsWindow.Show();
    }
    private void ShowGroups()
    {
        if (_groupWindow is { IsVisible: true }) { _groupWindow.Activate(); return; }
        _groupWindow = new(new GroupManagerViewModel(_groups));
        _groupWindow.Closed += (_, _) => { _main.LoadGroupsCommand.Execute(null); _main.RefreshHistory(); };
        _groupWindow.Show();
    }
    protected override void OnExit(ExitEventArgs e)
    {
        _maintenance?.Stop(); _context?.Dispose(); _monitor?.Dispose(); _hotkeys?.Dispose(); _tray?.Dispose();
        _factory?.Dispose(); ThemeManager.Dispose();
        _instance?.Dispose(); LogService.Shutdown(); base.OnExit(e);
    }
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogService.Fatal("Unhandled UI exception", e.Exception);
        System.Windows.MessageBox.Show(LocalizationManager.Instance["App_UnexpectedError"], LocalizationManager.Instance["App_Title"], MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true; Shutdown(1);
    }
    public static bool IsRunningAsAdmin()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
    public static void RestartAsAdmin()
    {
        if (Environment.ProcessPath is not string path) return;
        try
        {
            using var child = Process.Start(new ProcessStartInfo(path)
            { Arguments = $"--wait-for-process={Environment.ProcessId}", UseShellExecute = true, Verb = "runas" });
            if (child != null) Current.Shutdown();
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { }
        catch (Exception ex) { LogService.Error("Riavvio amministrativo", ex); System.Windows.MessageBox.Show(ex.Message, LocalizationManager.Instance["App_RestartFailed"]); }
    }
}
