using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ClipboardManager.Helpers;
using ClipboardManager.Models;
using ClipboardManager.Services;

namespace ClipboardManager.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly HotkeyService? _hotkeyService;
    [ObservableProperty] private int _maxClipCount;
    [ObservableProperty] private int _autoDeleteDays;
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _showNotifications;
    [ObservableProperty] private bool _captureImages;
    [ObservableProperty] private int _maxImageSizeKb;
    [ObservableProperty] private string _selectedTheme = "System";
    [ObservableProperty] private string _selectedLanguage = "en";
    [ObservableProperty] private string _showPopupHotkey = "Ctrl+Shift+V";
    [ObservableProperty] private int _filterAutoResetSeconds;
    [ObservableProperty] private bool _previewImageEnabled;
    [ObservableProperty] private bool _previewTextEnabled;
    [ObservableProperty] private int _previewDelayMs;
    [ObservableProperty] private int _previewSizePx;
    [ObservableProperty] private int _maxHistorySizeMb;
    [ObservableProperty] private int _maxTextSizeKb;
    [ObservableProperty] private int _tempRetentionHours;
    [ObservableProperty] private bool _respectClipboardPrivacy;
    [ObservableProperty] private bool _indexImageText;
    [ObservableProperty] private string _ocrLanguage = "";
    [ObservableProperty] private string _excludedApplications = "";
    [ObservableProperty] private string _syncFolder = "";
    [ObservableProperty] private bool _encryptSnippetExchange;
    [ObservableProperty] private string _statusMessage = "";
    public sealed record LanguageOption(string Code, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }
    public ObservableCollection<CaptureRule> Rules { get; } = [];
    public string[] AvailableThemes { get; } = ["Light", "Dark", "System"];
    public LanguageOption[] AvailableLanguages { get; } = [
        new("en", "English"),
        new("it", "Italiano")
    ];
    public IReadOnlyList<string> OcrLanguages { get; } = new[] { "" }.Concat(OcrService.AvailableLanguages).ToArray();

    partial void OnSelectedLanguageChanged(string value)
    {
        if (value is "en" or "it") LocalizationManager.Instance.SetLanguage(value);
    }

    public SettingsViewModel(SettingsService settings, HotkeyService? hotkeys = null)
    { _settingsService = settings; _hotkeyService = hotkeys; Apply(settings.Load()); }

    private void Apply(AppSettings s)
    {
        MaxClipCount = s.MaxClipCount; AutoDeleteDays = s.AutoDeleteDays; StartWithWindows = s.StartWithWindows;
        ShowNotifications = s.ShowNotifications; CaptureImages = s.CaptureImages; MaxImageSizeKb = s.MaxImageSizeKb;
        SelectedTheme = s.Theme; SelectedLanguage = s.Language; ShowPopupHotkey = s.ShowPopupHotkey; FilterAutoResetSeconds = s.FilterAutoResetSeconds;
        PreviewImageEnabled = s.PreviewImageEnabled; PreviewTextEnabled = s.PreviewTextEnabled;
        PreviewDelayMs = s.PreviewDelayMs; PreviewSizePx = s.PreviewSizePx; MaxHistorySizeMb = s.MaxHistorySizeMb;
        MaxTextSizeKb = s.MaxTextSizeKb; TempRetentionHours = s.TempRetentionHours; RespectClipboardPrivacy = s.RespectClipboardPrivacy;
        IndexImageText = s.IndexImageText; OcrLanguage = s.OcrLanguage; ExcludedApplications = s.ExcludedApplications;
        SyncFolder = s.SyncFolder; EncryptSnippetExchange = s.EncryptSnippetExchange;
        Rules.Clear(); foreach (var rule in s.CaptureRules) Rules.Add(rule);
    }

    [RelayCommand] private void Save()
    {
        var old = _settingsService.Load();
        var s = new AppSettings
        {
            MaxClipCount = MaxClipCount, AutoDeleteDays = AutoDeleteDays, StartWithWindows = StartWithWindows,
            ShowNotifications = ShowNotifications, CaptureImages = CaptureImages, MaxImageSizeKb = MaxImageSizeKb,
            Theme = SelectedTheme, Language = SelectedLanguage, ShowPopupHotkey = ShowPopupHotkey, FilterAutoResetSeconds = FilterAutoResetSeconds,
            PreviewImageEnabled = PreviewImageEnabled, PreviewTextEnabled = PreviewTextEnabled,
            PreviewDelayMs = PreviewDelayMs, PreviewSizePx = PreviewSizePx, MaxHistorySizeMb = MaxHistorySizeMb,
            MaxTextSizeKb = MaxTextSizeKb, TempRetentionHours = TempRetentionHours, RespectClipboardPrivacy = RespectClipboardPrivacy,
            IndexImageText = IndexImageText, OcrLanguage = OcrLanguage, ExcludedApplications = ExcludedApplications,
            SyncFolder = SyncFolder, EncryptSnippetExchange = EncryptSnippetExchange, CaptureRules = Rules.ToList()
        };
        var hotkeyChanged = false;
        var startupChanged = false;
        try
        {
            s.Validate();
            if (_hotkeyService != null && !_hotkeyService.ReRegisterShowPopupHotkey(s.ShowPopupHotkey))
                throw new InvalidOperationException(LocalizationManager.Instance["Error_HotkeyInUse"]);
            hotkeyChanged = true;
            _settingsService.SetStartWithWindows(s.StartWithWindows); startupChanged = true;
            _settingsService.Save(s);
            LocalizationManager.Instance.SetLanguage(s.Language);
            ThemeManager.CurrentTheme = Enum.Parse<ThemeManager.Theme>(s.Theme);
            StatusMessage = LocalizationManager.Instance["Status_SettingsSaved"];
        }
        catch (Exception ex)
        {
            if (hotkeyChanged) _hotkeyService?.ReRegisterShowPopupHotkey(old.ShowPopupHotkey);
            if (startupChanged)
            {
                try { _settingsService.SetStartWithWindows(old.StartWithWindows); }
                catch (Exception rollback) { LogService.Error("Ripristino avvio automatico", rollback); }
            }
            StatusMessage = ex.Message; LogService.Error("Salvataggio impostazioni", ex);
        }
    }

    [RelayCommand] private void Reset() { Apply(new()); StatusMessage = LocalizationManager.Instance["Status_DefaultsLoaded"]; }
}
