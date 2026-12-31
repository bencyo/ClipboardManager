using System.ComponentModel;
using System.Globalization;
using System.Resources;

namespace ClipboardManager.Services;

/// <summary>
/// Manages runtime localization and dynamic language switching.
/// </summary>
public sealed class LocalizationManager : INotifyPropertyChanged
{
    public static readonly LocalizationManager Instance = new();

    private readonly ResourceManager _rm = new(
        "ClipboardManager.Resources.Strings",
        typeof(LocalizationManager).Assembly);

    private CultureInfo _currentCulture = new("en");

    private LocalizationManager()
    {
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CurrentLanguage { get; private set; } = "en";
    public CultureInfo CurrentCulture => _currentCulture;

    public string this[string key] =>
        _rm.GetString(key, _currentCulture) ?? key;

    public string Format(string key, params object[] args)
    {
        var pattern = this[key];
        try
        {
            return string.Format(_currentCulture, pattern, args);
        }
        catch
        {
            return pattern;
        }
    }

    public void SetLanguage(string languageCode)
    {
        var code = string.Equals(languageCode, "it", StringComparison.OrdinalIgnoreCase) ? "it" : "en";
        var culture = new CultureInfo(code);
        _currentCulture = culture;

        Thread.CurrentThread.CurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;

        CurrentLanguage = code;

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
    }
}

