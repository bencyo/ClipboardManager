using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClipboardManager.Services;
using WpfSize = System.Windows.Size;

namespace ClipboardManager.Helpers;

/// <summary>
/// Provides utility methods for pixelation, cropping, bitmap conversions,
/// and visual rendering for image annotations.
/// </summary>
public static class ImageProcessingHelper
{
    /// <summary>
    /// Converts a PNG byte array to a WPF BitmapSource.
    /// </summary>
    public static BitmapSource? BytesToBitmapSource(byte[]? bytes)
    {
        if (bytes == null || bytes.Length == 0) return null;

        try
        {
            using var stream = new MemoryStream(bytes);
            var decoder = BitmapDecoder.Create(
                stream,
                BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad);

            if (decoder.Frames.Count > 0)
            {
                var frame = decoder.Frames[0];
                var writeable = new WriteableBitmap(frame);
                writeable.Freeze();
                return writeable;
            }
        }
        catch (Exception ex)
        {
            LogService.Error("Failed to convert bytes to BitmapSource", ex);
        }

        return null;
    }

    /// <summary>
    /// Converts a BitmapSource to a PNG byte array.
    /// </summary>
    public static byte[] BitmapSourceToBytes(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    /// <summary>
    /// Applies a pixelate / blur filter to a specific rectangular region of a BitmapSource.
    /// Returns a new WriteableBitmap with the pixelated area.
    /// </summary>
    public static WriteableBitmap ApplyPixelate(BitmapSource source, Int32Rect rect, int blockSize = 12)
    {
        // Normalize format to Bgra32
        var formatted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        var width = formatted.PixelWidth;
        var height = formatted.PixelHeight;

        var writeable = new WriteableBitmap(formatted);
        var stride = width * 4;
        var pixels = new byte[height * stride];
        writeable.CopyPixels(pixels, stride, 0);

        // Clamp rect to bitmap boundaries
        int x0 = Math.Max(0, Math.Min(rect.X, width - 1));
        int y0 = Math.Max(0, Math.Min(rect.Y, height - 1));
        int x1 = Math.Max(0, Math.Min(rect.X + rect.Width, width));
        int y1 = Math.Max(0, Math.Min(rect.Y + rect.Height, height));

        if (x1 <= x0 || y1 <= y0)
        {
            return writeable;
        }

        blockSize = Math.Max(4, blockSize);

        for (int by = y0; by < y1; by += blockSize)
        {
            for (int bx = x0; bx < x1; bx += blockSize)
            {
                int curBlockWidth = Math.Min(blockSize, x1 - bx);
                int curBlockHeight = Math.Min(blockSize, y1 - by);
                int totalPixels = curBlockWidth * curBlockHeight;

                if (totalPixels == 0) continue;

                long sumB = 0, sumG = 0, sumR = 0, sumA = 0;

                // Compute average color in block
                for (int py = 0; py < curBlockHeight; py++)
                {
                    int rowOffset = (by + py) * stride;
                    for (int px = 0; px < curBlockWidth; px++)
                    {
                        int index = rowOffset + (bx + px) * 4;
                        sumB += pixels[index];
                        sumG += pixels[index + 1];
                        sumR += pixels[index + 2];
                        sumA += pixels[index + 3];
                    }
                }

                byte avgB = (byte)(sumB / totalPixels);
                byte avgG = (byte)(sumG / totalPixels);
                byte avgR = (byte)(sumR / totalPixels);
                byte avgA = (byte)(sumA / totalPixels);

                // Fill block with average color
                for (int py = 0; py < curBlockHeight; py++)
                {
                    int rowOffset = (by + py) * stride;
                    for (int px = 0; px < curBlockWidth; px++)
                    {
                        int index = rowOffset + (bx + px) * 4;
                        pixels[index] = avgB;
                        pixels[index + 1] = avgG;
                        pixels[index + 2] = avgR;
                        pixels[index + 3] = avgA;
                    }
                }
            }
        }

        var result = new WriteableBitmap(width, height, source.DpiX, source.DpiY, PixelFormats.Bgra32, null);
        result.WritePixels(new Int32Rect(0, 0, width, height), pixels, stride, 0);
        result.Freeze();
        return result;
    }

    /// <summary>
    /// Crops a BitmapSource to the specified rectangle.
    /// </summary>
    public static BitmapSource CropBitmap(BitmapSource source, Int32Rect rect)
    {
        int x = Math.Max(0, Math.Min(rect.X, source.PixelWidth - 1));
        int y = Math.Max(0, Math.Min(rect.Y, source.PixelHeight - 1));
        int w = Math.Max(1, Math.Min(rect.Width, source.PixelWidth - x));
        int h = Math.Max(1, Math.Min(rect.Height, source.PixelHeight - y));

        var cropped = new CroppedBitmap(source, new Int32Rect(x, y, w, h));
        var writeable = new WriteableBitmap(cropped);
        writeable.Freeze();
        return writeable;
    }

    /// <summary>
    /// Renders a WPF visual element onto a BitmapSource with the exact pixel dimensions specified.
    /// </summary>
    public static RenderTargetBitmap RenderVisual(FrameworkElement visual, int pixelWidth, int pixelHeight, double dpiX = 96, double dpiY = 96)
    {
        var renderTarget = new RenderTargetBitmap(pixelWidth, pixelHeight, dpiX, dpiY, PixelFormats.Pbgra32);
        
        visual.Measure(new WpfSize(pixelWidth, pixelHeight));
        visual.Arrange(new Rect(0, 0, pixelWidth, pixelHeight));
        visual.UpdateLayout();

        renderTarget.Render(visual);
        renderTarget.Freeze();
        return renderTarget;
    }
}
