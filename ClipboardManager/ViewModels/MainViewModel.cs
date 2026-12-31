using System.Collections.ObjectModel;
using System.IO;
using System.Text.RegularExpressions;
using Application = System.Windows.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ClipboardManager.Models;
using ClipboardManager.Services;
using ClipboardManager.Views;
using MessageBox = System.Windows.MessageBox;

namespace ClipboardManager.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ClipSearchService _searchService;
    private readonly ClipboardMonitorService? _monitor;
    private readonly GroupService? _groupsService;
    private readonly ExportImportService? _export;
    private readonly SettingsService _settings;
    private readonly ActiveContextService? _activeContext;
    public PasteCoordinator PasteCoordinator { get; }
    private readonly SemaphoreSlim _pasteCommandGate = new(1, 1);
    private bool _busy;
    private CancellationTokenSource? _pasteCancellation;
    private readonly Queue<int> _pasteQueue = new();
    private bool _queuePlain;
    private int _generation;
    private int _loadedLimit = 100;
    private DateTime _lastPopupCloseTime = DateTime.UtcNow;
    private int _filterAutoResetSeconds = 60;

    [ObservableProperty] private ObservableCollection<ClipEntry> _clips = [];
    [ObservableProperty] private ObservableCollection<ClipGroup> _groups = [];
    [ObservableProperty] private ClipEntry? _selectedClip;
    [ObservableProperty] private ClipGroup? _selectedGroup;
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private string _sourceFilter = "";
    [ObservableProperty] private bool _otherFiltersVisible;
    [ObservableProperty] private DateTime? _dateFrom;
    [ObservableProperty] private DateTime? _dateTo;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private bool _isPopupVisible;
    [ObservableProperty] private string _filterMode = "All";
    [ObservableProperty] private bool _hasMore;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private int _queueCount;
    public bool HasQueuedClips => QueueCount > 0;
    partial void OnQueueCountChanged(int value) => OnPropertyChanged(nameof(HasQueuedClips));
    public bool IsPasting => _busy || PasteCoordinator.IsPasting;
    public ClipQuery CurrentQuery => new(FilterMode, SelectedGroup?.Id, SearchText, SourceFilter,
        DateFrom?.Date.ToUniversalTime(), DateTo?.Date.AddDays(1).ToUniversalTime(),
        ContextFilterActive, LastExternalContext);

    /// <summary>
    /// Live context string currently detected by ActiveContextService (URL or app title).
    /// Includes Clipboard Manager itself when its popup is in focus. Used for display/tooltip only.
    /// </summary>
    [ObservableProperty] private string _currentContext = "";

    /// <summary>
    /// Last context detected when the foreground window was NOT Clipboard Manager.
    /// Used for filtering: reflects where the user was before opening the popup.
    /// </summary>
    [ObservableProperty] private string _lastExternalContext = "";

    /// <summary>
    /// When true, the clip list shows ONLY entries that have a ContextFilter set AND whose
    /// ContextFilter token is contained in LastExternalContext.
    /// </summary>
    [ObservableProperty] private bool _contextFilterActive;

    public MainViewModel(ClipSearchService searchService, ClipboardMonitorService? clipboardMonitor = null,
        GroupService? groupService = null, ExportImportService? exportImportService = null,
        SettingsService? settings = null, PasteCoordinator? pasteCoordinator = null,
        ActiveContextService? activeContext = null)
    {
        _searchService = searchService; _monitor = clipboardMonitor; _groupsService = groupService;
        _export = exportImportService; _settings = settings ?? new SettingsService();
        PasteCoordinator = pasteCoordinator ?? new(monitor: clipboardMonitor);
        _activeContext = activeContext;
        if (_activeContext != null) _activeContext.ContextChanged += OnContextChanged;
        LoadGroups();
        ScheduleRefresh(false);
    }

    partial void OnContextFilterActiveChanged(bool value) => ScheduleRefresh(false);

    private void OnContextChanged(object? sender, string newContext)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess()) { dispatcher.BeginInvoke(() => OnContextChanged(sender, newContext)); return; }
        CurrentContext = newContext;
        if (_activeContext == null) return;
        var external = _activeContext.LastExternalContext;
        if (!string.IsNullOrEmpty(external) && external != LastExternalContext)
        {
            LastExternalContext = external;
            if (ContextFilterActive) ScheduleRefresh(false);
        }
    }

    /// <summary>
    /// Returns the last external context string (URL or app title before the popup opened).
    /// Used by ClipPropertiesWindow to pre-fill the ContextFilter field.
    /// </summary>
    public string GetCurrentContext() => LastExternalContext;

    partial void OnSearchTextChanged(string value) => ScheduleRefresh(true);
    partial void OnSourceFilterChanged(string value) => ScheduleRefresh(true);
    partial void OnDateFromChanged(DateTime? value) => ScheduleRefresh(false);
    partial void OnDateToChanged(DateTime? value) => ScheduleRefresh(false);
    partial void OnFilterModeChanged(string value) => ScheduleRefresh(false);
    partial void OnSelectedGroupChanged(ClipGroup? value)
    {
        if (value != null) FilterMode = "Group";
        ScheduleRefresh(false);
    }

    private async void ScheduleRefresh(bool debounce, bool keepLimit = false, bool selectFirst = false)
    {
        var version = Interlocked.Increment(ref _generation);
        if (!keepLimit) _loadedLimit = 100;
        try
        {
            if (debounce) await Task.Delay(240);
            if (version != _generation) return;
            await RefreshAsync(version, selectFirst);
        }
        catch (Exception ex)
        {
            if (version == _generation) ReportError(LocalizationManager.Instance["Op_LoadHistory"], ex);
        }
    }

    /// <summary>
    /// Fine-grained in-memory context filtering. The DB query only pre-filters to clips
    /// that have a ContextFilter set; here we keep the ones whose token (| separated) is
    /// contained in the current external context.
    /// </summary>
    private static List<ClipEntry> ApplyContextTokenMatch(List<ClipEntry> rows, string? externalContext)
    {
        if (string.IsNullOrWhiteSpace(externalContext)) return rows;
        return rows.Where(c =>
        {
            if (string.IsNullOrWhiteSpace(c.ContextFilter)) return false;
            var tokens = c.ContextFilter.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return tokens.Any(t => externalContext.Contains(t, StringComparison.OrdinalIgnoreCase));
        }).ToList();
    }

    private async Task RefreshAsync(int version, bool selectFirst = false)
    {
        IsLoading = true;
        var query = CurrentQuery;
        var limit = _loadedLimit;
        var selected = selectFirst ? null : SelectedClip?.Id;
        var ctxActive = ContextFilterActive;
        var ctxExternal = LastExternalContext;
        try
        {
            var result = await Task.Run(() =>
            {
                var rows = new List<ClipEntry>();
                for (var offset = 0; offset < limit; offset += 100)
                {
                    // Superseded searches are normal: stop without throwing from the worker.
                    if (version != Volatile.Read(ref _generation)) return (rows, matches: 0, total: 0);
                    var batch = _searchService.Query(query, 100, offset);
                    rows.AddRange(batch);
                    if (batch.Count < 100) break;
                }
                if (version != Volatile.Read(ref _generation)) return (rows, matches: 0, total: 0);
                // The DB query only pre-filters to clips that have a ContextFilter set when the
                // context filter is active; apply the fine-grained token matching in-memory here.
                if (ctxActive)
                {
                    rows = ApplyContextTokenMatch(rows, ctxExternal);
                    return (rows, matches: rows.Count, total: _searchService.GetTotalCount());
                }
                return (rows, matches: _searchService.Count(query), total: _searchService.GetTotalCount());
            });
            if (version != _generation) return;
            Clips = new(result.rows);
            SelectedClip = selectFirst ? Clips.FirstOrDefault() : (Clips.FirstOrDefault(c => c.Id == selected) ?? Clips.FirstOrDefault());
            HasMore = Clips.Count < result.matches;
            StatusText = LocalizationManager.Instance.Format("Status_ClipsCount", Clips.Count, result.matches, result.total) + (_monitor?.IsPaused == true ? $" · {LocalizationManager.Instance["Status_Paused"]}" : "");
        }
        finally { if (version == _generation) IsLoading = false; }
    }

    [RelayCommand] private Task LoadClips() { ScheduleRefresh(false, true); return Task.CompletedTask; }
    [RelayCommand] private Task LoadMore() { _loadedLimit += 100; ScheduleRefresh(false, true); return Task.CompletedTask; }
    private void SetFilter(string filter) { SelectedGroup = null; FilterMode = filter; ScheduleRefresh(false); }
    [RelayCommand] private void ShowAll() => SetFilter("All");
    [RelayCommand] private void ShowFavorites() => SetFilter("Favorites");
    [RelayCommand] private void ShowImportant() => SetFilter("Important");
    [RelayCommand] private void ShowTemp() => SetFilter("Temp");
    [RelayCommand] private void ShowTextOnly() => SetFilter("Text");
    [RelayCommand] private void ShowImagesOnly() => SetFilter("Images");
    [RelayCommand] private void ShowLinksOnly() => SetFilter("Links");
    [RelayCommand] private void ShowHotkeysOnly() => SetFilter("Hotkeys");
    [RelayCommand] private void ShowFilesOnly() => SetFilter("Files");
    [RelayCommand] private void ClearSearch() { SearchText = SourceFilter = ""; DateFrom = DateTo = null; }

    public ClipEntry GetFullClip(ClipEntry clip) => clip.IsSummary
        ? _searchService.GetById(clip.Id) ?? throw new InvalidOperationException(LocalizationManager.Instance["Error_ClipNoLongerAvailable"]) : clip;

    [RelayCommand] private Task PasteClip(ClipEntry? clip) => PasteEntries(clip == null ? [] : [clip]);
    [RelayCommand] private Task PasteMultiple(IList<ClipEntry>? clips) => PasteEntries(clips?.ToArray() ?? []);
    [RelayCommand] private Task PasteAsPlainText(ClipEntry? clip) => PasteTransformed(clip, TextTransformService.TransformType.PlainText);
    [RelayCommand] private Task PasteAsUppercase(ClipEntry? clip) => PasteTransformed(clip, TextTransformService.TransformType.Uppercase);
    [RelayCommand] private Task PasteAsLowercase(ClipEntry? clip) => PasteTransformed(clip, TextTransformService.TransformType.Lowercase);
    [RelayCommand] private Task PasteAsTitleCase(ClipEntry? clip) => PasteTransformed(clip, TextTransformService.TransformType.TitleCase);
    [RelayCommand] private Task PasteAsCamelCase(ClipEntry? clip) => PasteTransformed(clip, TextTransformService.TransformType.CamelCase);
    [RelayCommand] private Task PasteAsSnakeCase(ClipEntry? clip) => PasteTransformed(clip, TextTransformService.TransformType.SnakeCase);
    [RelayCommand] private Task PasteAsPascalCase(ClipEntry? clip) => PasteTransformed(clip, TextTransformService.TransformType.PascalCase);
    [RelayCommand] private Task PasteAsKebabCase(ClipEntry? clip) => PasteTransformed(clip, TextTransformService.TransformType.KebabCase);
    [RelayCommand] private Task PasteAsTrimmed(ClipEntry? clip) => PasteTransformed(clip, TextTransformService.TransformType.TrimWhitespace);
    [RelayCommand] private Task PasteAsSingleLine(ClipEntry? clip) => PasteTransformed(clip, TextTransformService.TransformType.SingleLine);
    [RelayCommand] private Task PasteAsSqlFormat(ClipEntry? clip) => PasteTransformed(clip, TextTransformService.TransformType.SqlFormat);
    [RelayCommand] private Task PasteWithoutEmptyLines(ClipEntry? clip) => PasteTransformed(clip, TextTransformService.TransformType.RemoveEmptyLines);

    private Task PasteTransformed(ClipEntry? clip, TextTransformService.TransformType transform) =>
        PasteEntries(clip == null ? [] : [clip], plain: true, transform: transform);

    public async Task<bool> PasteEntries(IReadOnlyList<ClipEntry> entries, bool plain = false, string? separator = null,
        TextTransformService.TransformType? transform = null, bool ocr = false)
    {
        if (entries.Count == 0 || !await _pasteCommandGate.WaitAsync(0)) return false;
        var target = PasteService.PreviousWindowHandle;
        _pasteCancellation = new CancellationTokenSource();
        var token = _pasteCancellation.Token;
        try
        {
            _busy = true;
            if (PasteService.IsTargetElevated(target))
            {
                if (MessageBox.Show(LocalizationManager.Instance["Dialog_ElevatedTargetPrompt"],
                    LocalizationManager.Instance["Op_Paste"], System.Windows.MessageBoxButton.YesNo) == System.Windows.MessageBoxResult.Yes) App.RestartAsAdmin();
                return false;
            }
            if (entries.Sum(c => c.SizeBytes) > 128L * 1024 * 1024)
                throw new InvalidOperationException(LocalizationManager.Instance["Error_SelectionTooLarge"]);
            var clips = await Task.Run(() => entries.Select(GetFullClip).ToArray(), token);
            foreach (var clip in clips)
            {
                if (plain && !ocr && clip.ContentType == ClipContentType.Image)
                    throw new InvalidOperationException(LocalizationManager.Instance["Error_UseOcrPaste"]);
                if (ocr)
                {
                    if (clip.ContentType != ClipContentType.Image || clip.BlobContent == null) return false;
                    var text = clip.OcrText ?? await OcrService.ExtractTextAsync(clip.BlobContent, _settings.Current.OcrLanguage);
                    if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException(LocalizationManager.Instance["Error_NoTextInImage"]);
                    _searchService.SaveOcr(clip.Id, text);
                    clip.ContentType = ClipContentType.Text; clip.TextContent = text; plain = true;
                }
                token.ThrowIfCancellationRequested();
                if (transform.HasValue && clip.ContentType != ClipContentType.Image)
                    clip.TextContent = TextTransformService.Transform(clip.TextContent ?? "", transform.Value);
            }
            await PasteCoordinator.PasteAsync(clips, target, HidePopup, plain, separator,
                c => { if (c.Id > 0) _searchService.RecordPaste(c.Id); }, token);
            ScheduleRefresh(false, true);
            return true;
        }
        catch (OperationCanceledException) { StatusText = LocalizationManager.Instance["Status_PasteCancelled"]; return false; }
        catch (Exception ex) { ReportError(LocalizationManager.Instance["Op_Paste"], ex); return false; }
        finally { _pasteCancellation.Dispose(); _pasteCancellation = null; _busy = false; _pasteCommandGate.Release(); }
    }
    public void CancelPendingPaste() => _pasteCancellation?.Cancel();

    public async Task StartPasteQueue(IReadOnlyList<ClipEntry> clips, bool plain)
    {
        if (IsPasting) return;
        _pasteQueue.Clear(); foreach (var clip in clips.Where(c => c.Id > 0)) _pasteQueue.Enqueue(clip.Id);
        _queuePlain = plain; QueueCount = _pasteQueue.Count;
        await PasteNextQueued();
    }
    [RelayCommand] private async Task PasteNextQueued()
    {
        if (IsPasting) return;
        try
        {
        while (_pasteQueue.TryPeek(out var id))
        {
            var clip = _searchService.GetById(id);
            if (clip == null) { _pasteQueue.Dequeue(); QueueCount = _pasteQueue.Count; continue; }
            if (await PasteEntries([clip], _queuePlain) && _pasteQueue.TryPeek(out var current) && current == id) _pasteQueue.Dequeue();
            QueueCount = _pasteQueue.Count; return;
        }
        }
        catch (Exception ex) { ReportError(LocalizationManager.Instance["Op_PasteQueue"], ex); }
    }
    [RelayCommand] private void ClearPasteQueue() { _pasteQueue.Clear(); QueueCount = 0; }


    [RelayCommand] private Task PasteOcrText(ClipEntry? clip) => PasteEntries(clip == null ? [] : [clip], ocr: true);
    [RelayCommand] private void EditImage(ClipEntry? clip) => Run(LocalizationManager.Instance["Op_EditImage"], () =>
    {
        if (clip == null) return;
        var full = GetFullClip(clip);
        if (full.ContentType == ClipContentType.Image && full.BlobContent != null)
            new ImageAnnotatorWindow(full.BlobContent, PasteCoordinator, PasteService.PreviousWindowHandle, full.IsPassword).Show();
    });

    private void Update(ClipEntry? clip, Action<ClipEntry> change) => Run(LocalizationManager.Instance["Op_SaveClip"], () =>
    {
        if (clip == null) return;
        change(clip); _searchService.SaveChanges(clip); ScheduleRefresh(false, true);
    });
    [RelayCommand] private void TogglePin(ClipEntry? clip) => Update(clip, c => c.IsPinned = !c.IsPinned);
    [RelayCommand] private void ToggleFavorite(ClipEntry? clip) => Update(clip, c => c.IsFavorite = !c.IsFavorite);
    [RelayCommand] private void ToggleImportant(ClipEntry? clip) => Update(clip, c => c.IsImportant = !c.IsImportant);
    [RelayCommand] private void ToggleTemp(ClipEntry? clip) => Update(clip, c =>
    { c.IsTemp = !c.IsTemp; c.ExpiresAt = c.IsTemp ? DateTime.UtcNow.AddHours(_settings.Current.TempRetentionHours) : null; });
    [RelayCommand] private void ToggleNeverDelete(ClipEntry? clip) => Update(clip, c => c.NeverDelete = !c.NeverDelete);
    [RelayCommand] private void TogglePassword(ClipEntry? clip) => Update(clip, c => c.IsPassword = !c.IsPassword);
    [RelayCommand] private void SetDescription(string? description) => Update(SelectedClip, c => c.Description = description?.Trim());
    public void MarkAsPassword(ClipEntry clip, string description) => Update(clip, c => { c.Description = description.Trim(); c.IsPassword = true; });
    public void SetHotkey(ClipEntry clip, string? hotkey) => Update(clip, c => c.Hotkey = string.IsNullOrWhiteSpace(hotkey) ? null : hotkey);
    public void SaveClipProperties(ClipEntry clip, string? description, bool password, string? hotkey, string? text,
        string? contextFilter = null) => Run(LocalizationManager.Instance["Op_ClipProperties"], () =>
        { _searchService.SaveProperties(clip, description, password, hotkey, text, contextFilter); ScheduleRefresh(false, true); });
    public ClipEntry? GetClipByHotkey(string hotkey) => _searchService.GetByHotkey(hotkey);
    [RelayCommand] private void DeleteClip(ClipEntry? clip) => Run(LocalizationManager.Instance["Op_DeleteClip"], () =>
        { if (clip != null) { _searchService.Delete(clip); ScheduleRefresh(false, true); } });

    [RelayCommand] private void LoadGroups() => Run(LocalizationManager.Instance["Op_LoadGroups"], () =>
    {
        if (_groupsService == null) return;
        var selected = SelectedGroup?.Id;
        Groups = new(_groupsService.GetAll());
        if (selected.HasValue) SelectedGroup = Groups.FirstOrDefault(g => g.Id == selected.Value);
    });
    [RelayCommand] private void CreateGroup(string? name) => Run(LocalizationManager.Instance["Op_CreateGroup"], () =>
        { if (!string.IsNullOrWhiteSpace(name)) { _groupsService?.Create(name); LoadGroups(); } });
    [RelayCommand] private void DeleteGroup(ClipGroup? group) => Run(LocalizationManager.Instance["Op_DeleteGroup"], () =>
        { if (group == null) return; _groupsService?.Delete(group.Id); LoadGroups(); if (SelectedGroup?.Id == group.Id) SetFilter("All"); });
    [RelayCommand] private void MoveToGroup(object? parameter) => Run(LocalizationManager.Instance["Op_AssignGroup"], () =>
        { if (parameter is Tuple<ClipEntry, ClipGroup?> t) { _groupsService?.MoveClipToGroup(t.Item1.Id, t.Item2?.Id); ScheduleRefresh(false); } });
    [RelayCommand] private void AssignGroup(ClipGroup? group) => Run(LocalizationManager.Instance["Op_AssignGroup"], () =>
        { if (SelectedClip != null) { _groupsService?.MoveClipToGroup(SelectedClip.Id, group?.Id); ScheduleRefresh(false); } });

    [RelayCommand] private Task ExportToJson() => ExportSelection(null);
    public async Task ExportSelection(IReadOnlyCollection<int>? ids)
    {
        if (_export == null) return;
        if (ids is { Count: 0 }) { StatusText = LocalizationManager.Instance["Status_SelectClipToExport"]; return; }
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = LocalizationManager.Instance["Filter_ExportArchives"],
            DefaultExt = ".clipbak", FileName = $"clipboard_{DateTime.Now:yyyyMMdd_HHmmss}"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            if (dialog.FilterIndex == 1)
            {
                var password = PasswordDialog.Ask(LocalizationManager.Instance["Title_BackupPassword"], true);
                if (password == null) return;
                await _export.ExportEncryptedAsync(dialog.FileName, password, ids);
            }
            else await _export.ExportToJsonAsync(dialog.FileName, ids);
            StatusText = LocalizationManager.Instance["Status_ExportComplete"];
        }
        catch (Exception ex) { ReportError(LocalizationManager.Instance["Op_Export"], ex); }
    }

    [RelayCommand] private async Task ImportFromJson()
    {
        if (_export == null) return;
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = LocalizationManager.Instance["Filter_ImportArchives"] };
        if (dialog.ShowDialog() != true) return;
        try
        {
            using var file = File.OpenRead(dialog.FileName);
            var header = new byte[8]; var read = file.Read(header, 0, header.Length);
            var encrypted = read == 8 && System.Text.Encoding.ASCII.GetString(header) == "CLIPBAK1";
            var password = encrypted ? PasswordDialog.Ask(LocalizationManager.Instance["Title_BackupPassword"], false) : null;
            if (encrypted && password == null) return;
            var result = await _export.ImportFromJsonAsync(dialog.FileName, password);
            await Task.Run(() => _searchService.EnforceRetention(_settings.Current));
            ScheduleRefresh(false); LoadGroups(); StatusText = result.Message;
        }
        catch (Exception ex) { ReportError(LocalizationManager.Instance["Op_Import"], ex); }
    }

    [RelayCommand] private async Task ExportDatabase()
    {
        if (_export == null) return;
        var dialog = new Microsoft.Win32.SaveFileDialog { Filter = LocalizationManager.Instance["Filter_SqliteDatabase"], DefaultExt = ".db", FileName = $"clipboard_{DateTime.Now:yyyyMMdd_HHmmss}.db" };
        if (dialog.ShowDialog() != true) return;
        try { await Task.Run(() => _export.ExportDatabaseFile(dialog.FileName)); StatusText = LocalizationManager.Instance["Status_SqliteBackupComplete"]; }
        catch (Exception ex) { ReportError(LocalizationManager.Instance["Op_DatabaseBackup"], ex); }
    }

    [RelayCommand] private async Task RestoreDatabase()
    {
        if (_export == null) return;
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = LocalizationManager.Instance["Filter_SqliteDatabase"] };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var result = await _export.RestoreDatabaseAsync(dialog.FileName);
            await Task.Run(() => _searchService.EnforceRetention(_settings.Current));
            ScheduleRefresh(false); LoadGroups(); StatusText = result.Message;
        }
        catch (Exception ex) { ReportError(LocalizationManager.Instance["Op_DatabaseRestore"], ex); }
    }

    [RelayCommand] private async Task IndexImages()
    {
        if (_monitor == null) return;
        try { var count = await _monitor.IndexExistingImagesAsync(); StatusText = LocalizationManager.Instance.Format("Status_ImagesQueuedForOcr", count); }
        catch (Exception ex) { ReportError(LocalizationManager.Instance["Op_OcrIndexing"], ex); }
    }

    [RelayCommand] private async Task ArchiveStats()
    {
        try
        {
            var stats = await Task.Run(_searchService.GetStats);
            MessageBox.Show(LocalizationManager.Instance.Format("Dialog_ArchiveStatsBody", stats.Count, stats.ContentBytes / 1048576d, stats.DatabaseBytes / 1048576d), LocalizationManager.Instance["Dialog_ArchiveStatsTitle"]);
        }
        catch (Exception ex) { ReportError(LocalizationManager.Instance["Op_ArchiveStats"], ex); }
    }

    [RelayCommand] private async Task CompactArchive()
    {
        try { await _searchService.CompactAsync(); StatusText = LocalizationManager.Instance["Status_ArchiveCompacted"]; }
        catch (Exception ex) { ReportError(LocalizationManager.Instance["Op_Compact"], ex); }
    }

    [RelayCommand] private async Task ClearFiltered()
    {
        var query = CurrentQuery;
        if (MessageBox.Show(LocalizationManager.Instance["Dialog_ClearFilteredConfirm"],
            LocalizationManager.Instance["Dialog_ClearArchiveTitle"], System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning) != System.Windows.MessageBoxResult.Yes) return;
        try { var count = await Task.Run(() => _searchService.DeleteMatching(query)); ScheduleRefresh(false); StatusText = LocalizationManager.Instance.Format("Status_ClipsDeleted", count); }
        catch (Exception ex) { ReportError(LocalizationManager.Instance["Op_ClearArchive"], ex); }
    }

    [RelayCommand] private void TogglePause()
    {
        if (_monitor == null) return;
        if (_monitor.IsPaused) _monitor.Resume(); else _monitor.Pause(TimeSpan.FromMinutes(15));
        ScheduleRefresh(false, true);
    }

    public void SetFilterAutoResetSeconds(int seconds) => _filterAutoResetSeconds = seconds;
    public void ShowPopup()
    {
        if (_filterAutoResetSeconds > 0 && (DateTime.UtcNow - _lastPopupCloseTime).TotalSeconds >= _filterAutoResetSeconds)
        { ClearSearch(); SetFilter("All"); ContextFilterActive = false; OtherFiltersVisible = false; }
        // Snapshot the external context directly from the service before refreshing, so the
        // context filter uses the most up-to-date value even if the background timer hasn't fired.
        if (_activeContext != null)
        {
            var ext = _activeContext.LastExternalContext;
            if (!string.IsNullOrEmpty(ext)) LastExternalContext = ext;
        }
        SelectedClip = Clips.FirstOrDefault();
        ScheduleRefresh(false, keepLimit: true, selectFirst: true);
        IsPopupVisible = true;
    }
    public void HidePopup() { IsPopupVisible = false; _lastPopupCloseTime = DateTime.UtcNow; }
    public void OnClipCaptured(ClipEntry entry)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess()) dispatcher.BeginInvoke(() => ScheduleRefresh(false, true, selectFirst: true));
        else ScheduleRefresh(false, true, selectFirst: true);
    }
    public void RefreshHistory() => ScheduleRefresh(false, true);
    private void Run(string operation, Action action) { try { action(); } catch (Exception ex) { ReportError(operation, ex); } }
    private void ReportError(string operation, Exception ex)
    {
        LogService.Error(operation, ex); StatusText = $"{operation}: {ex.Message}";
        if (IsPopupVisible || operation != LocalizationManager.Instance["Op_LoadHistory"] && operation != LocalizationManager.Instance["Op_LoadGroups"])
            MessageBox.Show(StatusText, LocalizationManager.Instance["App_Title"], System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
    }
}
