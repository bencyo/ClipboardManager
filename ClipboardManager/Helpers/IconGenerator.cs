using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace ClipboardManager.Helpers;

/// <summary>
/// Generates the application icon programmatically.
/// Creates a simple clipboard icon.
/// </summary>
public static class IconGenerator
{
    /// <summary>
    /// Generate and save the application icon to the specified path.
    /// </summary>
    public static void GenerateIcon(string outputPath)
    {
        using var bitmap = new Bitmap(256, 256);
        using var g = Graphics.FromImage(bitmap);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        // Clipboard body (rounded rectangle)
        using var bodyBrush = new SolidBrush(Color.FromArgb(59, 130, 246)); // Blue
        using var bodyPath = CreateRoundedRect(40, 60, 176, 180, 16);
        g.FillPath(bodyBrush, bodyPath);

        // Clipboard clip (top)
        using var clipBrush = new SolidBrush(Color.FromArgb(30, 64, 175)); // Darker blue
        var clipRect = new Rectangle(88, 30, 80, 50);
        using var clipPath = CreateRoundedRect(88, 30, 80, 50, 10);
        g.FillPath(clipBrush, clipPath);

        // Inner white area (paper)
        using var paperBrush = new SolidBrush(Color.FromArgb(240, 249, 255));
        using var paperPath = CreateRoundedRect(60, 90, 136, 140, 8);
        g.FillPath(paperBrush, paperPath);

        // Text lines on paper
        using var linePen = new Pen(Color.FromArgb(148, 163, 184), 6);
        g.DrawLine(linePen, 80, 120, 176, 120);
        g.DrawLine(linePen, 80, 145, 160, 145);
        g.DrawLine(linePen, 80, 170, 170, 170);
        g.DrawLine(linePen, 80, 195, 140, 195);

        // Save as ICO
        SaveAsIcon(bitmap, outputPath);
    }

    private static GraphicsPath CreateRoundedRect(int x, int y, int width, int height, int radius)
    {
        var path = new GraphicsPath();
        var diameter = radius * 2;

        path.AddArc(x, y, diameter, diameter, 180, 90);
        path.AddArc(x + width - diameter, y, diameter, diameter, 270, 90);
        path.AddArc(x + width - diameter, y + height - diameter, diameter, diameter, 0, 90);
        path.AddArc(x, y + height - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();

        return path;
    }

    /// <summary>
    /// Save a bitmap as an ICO file with multiple sizes.
    /// </summary>
    private static void SaveAsIcon(Bitmap source, string outputPath)
    {
        using var fs = new FileStream(outputPath, FileMode.Create);
        using var bw = new BinaryWriter(fs);

        // ICO header
        bw.Write((short)0);   // Reserved
        bw.Write((short)1);   // Type: ICO
        bw.Write((short)3);   // Number of images

        var sizes = new[] { 16, 32, 256 };
        var imageDataList = new List<byte[]>();

        // Calculate offset (header + 3 directory entries)
        var offset = 6 + (sizes.Length * 16);

        // Write directory entries
        foreach (var size in sizes)
        {
            using var resized = new Bitmap(source, size, size);
            using var ms = new MemoryStream();
            resized.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            var data = ms.ToArray();
            imageDataList.Add(data);

            bw.Write((byte)(size == 256 ? 0 : size)); // Width (0 = 256)
            bw.Write((byte)(size == 256 ? 0 : size)); // Height
            bw.Write((byte)0);    // Color palette
            bw.Write((byte)0);    // Reserved
            bw.Write((short)1);   // Color planes
            bw.Write((short)32);  // Bits per pixel
            bw.Write(data.Length); // Size of image data
            bw.Write(offset);     // Offset to image data

            offset += data.Length;
        }

        // Write image data
        foreach (var data in imageDataList)
        {
            bw.Write(data);
        }
    }
}
