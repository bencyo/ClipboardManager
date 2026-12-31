using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace ClipboardManager.Services;

public static class OcrService
{
    public static IReadOnlyList<string> AvailableLanguages => OcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag).ToArray();
    public static async Task<string?> ExtractTextAsync(byte[] imageBytes, string? language = null)
    {
        if (imageBytes.Length == 0) return null;
        using var stream = new InMemoryRandomAccessStream(); await stream.WriteAsync(imageBytes.AsBuffer()); stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var max = OcrEngine.MaxImageDimension;
        var scale = Math.Min(1.0, (double)max / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
        var transform = new BitmapTransform { ScaledWidth = (uint)Math.Max(1, decoder.PixelWidth * scale), ScaledHeight = (uint)Math.Max(1, decoder.PixelHeight * scale) };
        using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
            transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
        var engine = string.IsNullOrWhiteSpace(language) ? OcrEngine.TryCreateFromUserProfileLanguages() : OcrEngine.TryCreateFromLanguage(new Language(language));
        if (engine == null) throw new InvalidOperationException(LocalizationManager.Instance["Error_OcrLanguageNotInstalled"]);
        var result = await engine.RecognizeAsync(bitmap);
        var text = string.Join(Environment.NewLine, result.Lines.Select(l => l.Text)).Trim();
        return text.Length == 0 ? null : text;
    }
}
