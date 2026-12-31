using System.Globalization;
using System.Windows.Data;
using ClipboardManager.Services;

namespace ClipboardManager.Helpers;

/// <summary>
/// Converts a byte array (PNG blob) to a BitmapImage for display in the UI.
/// Generates a thumbnail at a fixed decode size for performance.
/// </summary>
public class ImageThumbnailConverter : IValueConverter
{
    /// <summary>
    /// Maximum thumbnail dimension in pixels.
    /// </summary>
    public int ThumbnailWidth { get; set; } = 80;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not byte[] imageBytes || imageBytes.Length == 0)
            return null;

        try
        {
            return ImagePayload.Decode(imageBytes, ThumbnailWidth);
        }
        catch
        {
            return null;
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
