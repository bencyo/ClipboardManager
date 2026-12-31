using ClipboardManager.Services;

namespace ClipboardManager.Models;

/// <summary>
/// Application settings persisted as JSON.
/// </summary>
public class AppSettings
{
    /// <summary>
    /// Maximum number of clips to keep in history.
    /// </summary>
    public int MaxClipCount { get; set; } = 5000;

    /// <summary>
    /// Days after which old clips are automatically deleted (0 = never).
    /// </summary>
    public int AutoDeleteDays { get; set; } = 0;

    /// <summary>
    /// Global hotkey to show the clipboard popup (e.g. "Ctrl+Shift+V").
    /// </summary>
    public string ShowPopupHotkey { get; set; } = "Ctrl+Shift+V";

    /// <summary>
    /// Whether to start with Windows.
    /// </summary>
    public bool StartWithWindows { get; set; } = true;

    /// <summary>
    /// Whether to show notifications on new clips.
    /// </summary>
    public bool ShowNotifications { get; set; } = false;

    /// <summary>
    /// Whether to store images.
    /// </summary>
    public bool CaptureImages { get; set; } = true;

    /// <summary>
    /// Maximum image size in KB to store (0 = unlimited).
    /// </summary>
    public int MaxImageSizeKb { get; set; } = 10240; // 10 MB

    /// <summary>
    /// Theme: Light, Dark, System
    /// </summary>
    public string Theme { get; set; } = "System";

    /// <summary>
    /// Application language: "en", "it"
    /// </summary>
    public string Language { get; set; } = "en";

    /// <summary>
    /// Seconds of inactivity (popup not opened) after which filters are automatically cleared.
    /// 0 = never auto-clear.
    /// </summary>
    public int FilterAutoResetSeconds { get; set; } = 60;

    // ─── Preview Settings ────────────────────────────────────────────

    /// <summary>
    /// Whether to show image preview on hover/selection.
    /// </summary>
    public bool PreviewImageEnabled { get; set; } = true;

    /// <summary>
    /// Whether to show text preview on hover/selection.
    /// </summary>
    public bool PreviewTextEnabled { get; set; } = true;

    /// <summary>
    /// Delay in milliseconds before showing the preview popup.
    /// </summary>
    public int PreviewDelayMs { get; set; } = 400;

    /// <summary>
    /// Maximum size in pixels for the preview popup (width and height).
    /// </summary>
    public int PreviewSizePx { get; set; } = 400;

    public int MaxHistorySizeMb { get; set; } = 500;
    public int MaxTextSizeKb { get; set; } = 1024;
    public int TempRetentionHours { get; set; } = 24;
    public bool RespectClipboardPrivacy { get; set; } = true;
    public bool IndexImageText { get; set; } = true;
    public string OcrLanguage { get; set; } = "";
    public string ExcludedApplications { get; set; } = "";
    public List<CaptureRule> CaptureRules { get; set; } = [];
    public string SyncFolder { get; set; } = "";
    public bool EncryptSnippetExchange { get; set; } = true;

    public void Validate()
    {
        if (MaxClipCount is < 1 or > 1000000) throw new ArgumentException(LocalizationManager.Instance["Error_MaxClipCountRange"]);
        if (AutoDeleteDays is < 0 or > 36500) throw new ArgumentException(LocalizationManager.Instance["Error_AutoDeleteDaysRange"]);
        if (MaxImageSizeKb is < 0 or > 1048576 || MaxTextSizeKb is < 1 or > 1048576)
            throw new ArgumentException(LocalizationManager.Instance["Error_ContentLimitsInvalid"]);
        if (MaxHistorySizeMb is < 1 or > 1048576) throw new ArgumentException(LocalizationManager.Instance["Error_MaxHistorySizeMbRange"]);
        if (TempRetentionHours is < 1 or > 8760) throw new ArgumentException(LocalizationManager.Instance["Error_TempRetentionHoursRange"]);
        if (FilterAutoResetSeconds is < 0 or > 86400 || PreviewDelayMs is < 100 or > 10000 || PreviewSizePx is < 100 or > 1600)
            throw new ArgumentException(LocalizationManager.Instance["Error_PreviewSettingsInvalid"]);
        if (Theme is not ("System" or "Light" or "Dark")) throw new ArgumentException(LocalizationManager.Instance["Error_InvalidTheme"]);
        if (Language is not ("en" or "it")) throw new ArgumentException(LocalizationManager.Instance["Error_InvalidLanguage"]);
        if (!Services.HotkeyService.IsValidHotkey(ShowPopupHotkey)) throw new ArgumentException(LocalizationManager.Instance["Error_InvalidHotkey"]);
        if (CaptureRules == null || CaptureRules.Count > 100) throw new ArgumentException(LocalizationManager.Instance["Error_Max100Rules"]);
        foreach (var rule in CaptureRules) rule.Validate();
    }
}

public class CaptureRule
{
    public string Application { get; set; } = "";
    public ClipContentType? ContentType { get; set; }
    public bool Exclude { get; set; }
    public string Group { get; set; } = "";
    public string Tags { get; set; } = "";
    public int RetentionMinutes { get; set; }

    public void Validate()
    {
        if (Application.Length > 200 || Group.Length > 200 || Tags.Length > 500 || RetentionMinutes is < 0 or > 5256000)
            throw new ArgumentException(LocalizationManager.Instance["Error_InvalidRule"]);
        if (ContentType.HasValue && !Enum.IsDefined(ContentType.Value)) throw new ArgumentException(LocalizationManager.Instance["Error_InvalidRuleContentType"]);
    }
}
