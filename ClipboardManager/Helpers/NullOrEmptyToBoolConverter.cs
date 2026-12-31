using System.Globalization;
using System.Windows.Data;

namespace ClipboardManager.Helpers;

/// <summary>
/// Returns true if the string value is NOT null or empty.
/// Used to detect if a Description is present.
/// </summary>
public class NullOrEmptyToBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return !string.IsNullOrEmpty(value as string);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
