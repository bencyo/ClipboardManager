using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows;

namespace ClipboardManager.Services;

public static class ImagePayload
{
    public const long MaxPixels = 64000000;
    public static BitmapSource Decode(byte[] bytes, int maxDimension = 0)
    {
        var (width, height) = Dimensions(bytes);
        using var stream = new MemoryStream(bytes);
        var image = new BitmapImage(); image.BeginInit(); image.StreamSource = stream;
        image.CacheOption = BitmapCacheOption.OnLoad;
        if (maxDimension > 0 && Math.Max(width, height) > maxDimension)
        {
            if (width >= height) image.DecodePixelWidth = maxDimension;
            else image.DecodePixelHeight = maxDimension;
        }
        image.EndInit();
        if ((long)image.PixelWidth * image.PixelHeight > MaxPixels) throw new ArgumentException(LocalizationManager.Instance["Error_ImageExceeds64MP"]);
        image.Freeze(); return image;
    }
    public static void Validate(byte[] bytes) => _ = Dimensions(bytes);
    public static long PixelCount(byte[] bytes)
    {
        var (width, height) = Dimensions(bytes); return (long)width * height;
    }
    private static (int Width, int Height) Dimensions(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        var frame = decoder.Frames[0];
        if (frame.PixelWidth < 1 || frame.PixelHeight < 1 || (long)frame.PixelWidth * frame.PixelHeight > MaxPixels)
            throw new ArgumentException(LocalizationManager.Instance["Error_InvalidImageDimensions"]);
        return (frame.PixelWidth, frame.PixelHeight);
    }
    public static byte[] Encode(BitmapSource image, int thumbnailWidth = 0)
    {
        if ((long)image.PixelWidth * image.PixelHeight > MaxPixels) throw new ArgumentException(LocalizationManager.Instance["Error_ImageExceeds64MP"]);
        if (thumbnailWidth > 0 && Math.Max(image.PixelWidth, image.PixelHeight) > thumbnailWidth)
        {
            var scale = (double)thumbnailWidth / Math.Max(image.PixelWidth, image.PixelHeight);
            image = new TransformedBitmap(image, new System.Windows.Media.ScaleTransform(scale, scale));
        }
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = new MemoryStream(); encoder.Save(stream); return stream.ToArray();
    }
    public static byte[] EncodeForFile(BitmapSource image, bool jpeg)
    {
        if (!jpeg) return Encode(image);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        { dc.DrawRectangle(System.Windows.Media.Brushes.White, null, new Rect(0, 0, image.PixelWidth, image.PixelHeight)); dc.DrawImage(image, new Rect(0, 0, image.PixelWidth, image.PixelHeight)); }
        var opaque = new RenderTargetBitmap(image.PixelWidth, image.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        opaque.Render(visual);
        var encoder = new JpegBitmapEncoder { QualityLevel = 92 };
        encoder.Frames.Add(BitmapFrame.Create(opaque));
        using var stream = new MemoryStream(); encoder.Save(stream); return stream.ToArray();
    }
}
