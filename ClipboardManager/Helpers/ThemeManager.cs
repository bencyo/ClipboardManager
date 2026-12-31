using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Application = System.Windows.Application;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;

namespace ClipboardManager.Helpers;

/// <summary>
/// Manages application theme (Light, Dark, System).
/// Provides resource dictionaries for colors and brushes.
/// </summary>
public static class ThemeManager
{
    public enum Theme
    {
        Light,
        Dark,
        System
    }

    private static Theme _currentTheme = Theme.System;

    public static Theme CurrentTheme
    {
        get => _currentTheme;
        set
        {
            _currentTheme = value;
            ApplyTheme(value);
        }
    }

    /// <summary>
    /// Apply the specified theme to the application resources.
    /// </summary>
    public static void ApplyTheme(Theme theme)
    {
        var effectiveTheme = theme == Theme.System ? GetSystemTheme() : theme;

        var resources = Application.Current.Resources;

        if (effectiveTheme == Theme.Dark)
        {
            resources["WindowBackground"] = new SolidColorBrush(Color.FromRgb(30, 30, 30));
            resources["CardBackground"] = new SolidColorBrush(Color.FromRgb(45, 45, 45));
            resources["SearchBarBackground"] = new SolidColorBrush(Color.FromRgb(55, 55, 55));
            resources["StatusBarBackground"] = new SolidColorBrush(Color.FromRgb(38, 38, 38));
            resources["BorderColor"] = new SolidColorBrush(Color.FromRgb(60, 60, 60));
            resources["TextPrimary"] = new SolidColorBrush(Color.FromRgb(230, 230, 230));
            resources["TextSecondary"] = new SolidColorBrush(Color.FromRgb(160, 160, 160));
            resources["TextTertiary"] = new SolidColorBrush(Color.FromRgb(120, 120, 120));
            resources["ItemHoverBackground"] = new SolidColorBrush(Color.FromRgb(55, 55, 55));
            resources["ItemSelectedBackground"] = new SolidColorBrush(Color.FromRgb(40, 80, 120));
            resources["SeparatorColor"] = new SolidColorBrush(Color.FromRgb(50, 50, 50));
            resources["AccentColor"] = new SolidColorBrush(Color.FromRgb(96, 165, 250));
        }
        else
        {
            resources["WindowBackground"] = new SolidColorBrush(Color.FromRgb(250, 250, 250));
            resources["CardBackground"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            resources["SearchBarBackground"] = new SolidColorBrush(Color.FromRgb(240, 240, 240));
            resources["StatusBarBackground"] = new SolidColorBrush(Color.FromRgb(240, 240, 240));
            resources["BorderColor"] = new SolidColorBrush(Color.FromRgb(204, 204, 204));
            resources["TextPrimary"] = new SolidColorBrush(Color.FromRgb(30, 30, 30));
            resources["TextSecondary"] = new SolidColorBrush(Color.FromRgb(100, 100, 100));
            resources["TextTertiary"] = new SolidColorBrush(Color.FromRgb(150, 150, 150));
            resources["ItemHoverBackground"] = new SolidColorBrush(Color.FromRgb(245, 245, 245));
            resources["ItemSelectedBackground"] = new SolidColorBrush(Color.FromRgb(227, 242, 253));
            resources["SeparatorColor"] = new SolidColorBrush(Color.FromRgb(224, 224, 224));
            resources["AccentColor"] = new SolidColorBrush(Color.FromRgb(37, 99, 235));
        }
    }

    /// <summary>
    /// Detect the current Windows system theme (dark or light).
    /// </summary>
    private static Theme GetSystemTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            if (value is int intValue)
            {
                return intValue == 0 ? Theme.Dark : Theme.Light;
            }
        }
        catch
        {
            // Fallback to light
        }
        return Theme.Light;
    }

    /// <summary>
    /// Initialize theme resources with default values.
    /// </summary>
    public static void Initialize()
    {
        SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
        SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
        var resources = Application.Current.Resources;
        if (!resources.MergedDictionaries.Any(d => d.Source?.OriginalString.Contains("Helpers/Controls.xaml") == true))
            resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/ClipboardManager;component/Helpers/Controls.xaml", UriKind.Relative) });

        // Ensure all keys exist before applying theme
        resources["WindowBackground"] = Brushes.White;
        resources["CardBackground"] = Brushes.White;
        resources["SearchBarBackground"] = Brushes.LightGray;
        resources["StatusBarBackground"] = Brushes.LightGray;
        resources["BorderColor"] = Brushes.Gray;
        resources["TextPrimary"] = Brushes.Black;
        resources["TextSecondary"] = Brushes.DarkGray;
        resources["TextTertiary"] = Brushes.Gray;
        resources["ItemHoverBackground"] = Brushes.WhiteSmoke;
        resources["ItemSelectedBackground"] = Brushes.LightBlue;
        resources["SeparatorColor"] = Brushes.LightGray;
        resources["AccentColor"] = Brushes.DodgerBlue;

        ApplyTheme(_currentTheme);
    }

    private static void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (_currentTheme == Theme.System)
            Application.Current?.Dispatcher.BeginInvoke(() => ApplyTheme(Theme.System));
    }

    public static void Dispose() => SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
}
