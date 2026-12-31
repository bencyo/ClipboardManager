// Script to generate the app icon - run with: dotnet script generate-icon.csx
// Or the icon is auto-generated on first app launch.
using System.Drawing;
using System.Drawing.Drawing2D;

var outputPath = "Resources/app.ico";
Directory.CreateDirectory("Resources");

using var bitmap = new Bitmap(256, 256);
using var g = Graphics.FromImage(bitmap);

g.SmoothingMode = SmoothingMode.AntiAlias;
g.Clear(Color.Transparent);

using var bodyBrush = new SolidBrush(Color.FromArgb(59, 130, 246));
using var bodyPath = CreateRoundedRect(40, 60, 176, 180, 16);
g.FillPath(bodyBrush, bodyPath);

using var clipBrush = new SolidBrush(Color.FromArgb(30, 64, 175));
using var clipPath = CreateRoundedRect(88, 30, 80, 50, 10);
g.FillPath(clipBrush, clipPath);

using var paperBrush = new SolidBrush(Color.FromArgb(240, 249, 255));
using var paperPath = CreateRoundedRect(60, 90, 136, 140, 8);
g.FillPath(paperBrush, paperPath);

using var linePen = new Pen(Color.FromArgb(148, 163, 184), 6);
g.DrawLine(linePen, 80, 120, 176, 120);
g.DrawLine(linePen, 80, 145, 160, 145);
g.DrawLine(linePen, 80, 170, 170, 170);
g.DrawLine(linePen, 80, 195, 140, 195);

// Save as PNG for now (ICO generation requires more code)
bitmap.Save("Resources/app.png", System.Drawing.Imaging.ImageFormat.Png);
Console.WriteLine("Icon generated at Resources/app.png");

static GraphicsPath CreateRoundedRect(int x, int y, int width, int height, int radius)
{
    var path = new GraphicsPath();
    var d = radius * 2;
    path.AddArc(x, y, d, d, 180, 90);
    path.AddArc(x + width - d, y, d, d, 270, 90);
    path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
    path.AddArc(x, y + height - d, d, d, 90, 90);
    path.CloseFigure();
    return path;
}
