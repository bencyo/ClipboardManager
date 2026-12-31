using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ClipboardManager.Helpers;

/// <summary>
/// Returns Visible if the string is NOT null or empty, Collapsed otherwise.
/// </summary>
public class NullOrEmptyToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return string.IsNullOrEmpty(value as string) ? Visibility.Collapsed : Visibility.Visible;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
