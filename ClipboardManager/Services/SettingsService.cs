using System.IO;
using System.Text.Json;
using ClipboardManager.Models;
using Microsoft.Win32;

namespace ClipboardManager.Services;

public class SettingsService
{
    private readonly string _settingsPath;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private AppSettings? _current;
    public event EventHandler<AppSettings>? Changed;
    public AppSettings Current => _current ??= Load();
    public SettingsService(string? settingsPath = null)
    {
        _settingsPath = settingsPath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClipboardManager", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_settingsPath))!);
    }
    public AppSettings Load()
    {
        if (_current != null) return Clone(_current);
        try
        {
            var settings = File.Exists(_settingsPath) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsPath), JsonOptions) ?? new() : new AppSettings();
            settings.Validate(); _current = settings;
        }
        catch (Exception ex)
        {
            LogService.Warn($"Impostazioni non leggibili: {ex.GetType().Name}. Uso dei valori predefiniti; file originale conservato.");
            _current = new AppSettings();
        }
        return Clone(_current);
    }
    public static AppSettings Clone(AppSettings settings) => JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;
    public void Save(AppSettings settings)
    {
        settings.Validate();
        var temp = _settingsPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllText(temp, JsonSerializer.Serialize(settings, JsonOptions)); File.Move(temp, _settingsPath, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        _current = Clone(settings); Changed?.Invoke(this, Clone(settings));
    }
    public void SetStartWithWindows(bool enable)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", writable: true);
        if (enable)
        {
            var path = Environment.ProcessPath ?? throw new InvalidOperationException(LocalizationManager.Instance["Error_AppPathUnavailable"]);
            key.SetValue("ClipboardManager", $"\"{path}\"");
        }
        else key.DeleteValue("ClipboardManager", false);
    }
}
