#:package System.Drawing.Common@10.0.0
#:property TargetFramework=net10.0-windows

// Renders the Taskunja logo (same geometry as docs/logo.svg) into the Windows icon + PNG assets.
// Run:  dotnet run tools/make-icons.cs -- windows/Taskunja.App/Assets
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

var outDir = args.Length > 0 ? args[0] : "windows/Taskunja.App/Assets";
Directory.CreateDirectory(outDir);

Bitmap Render(int size, bool background = true)
{
    var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
    using var g = Graphics.FromImage(bmp);
    g.SmoothingMode = SmoothingMode.AntiAlias;
    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
    g.Clear(Color.Transparent);
    // Logo coordinates are in a 108 unit box; the rounded square spans 4..104.
    var k = size / 100f;
    g.TranslateTransform(-4 * k, -4 * k);
    g.ScaleTransform(k, k);

    if (background)
    {
        using var path = new GraphicsPath();
        float x = 4, y = 4, w = 100, r = 28;
        path.AddArc(x, y, r * 2, r * 2, 180, 90);
        path.AddArc(x + w - r * 2, y, r * 2, r * 2, 270, 90);
        path.AddArc(x + w - r * 2, y + w - r * 2, r * 2, r * 2, 0, 90);
        path.AddArc(x, y + w - r * 2, r * 2, r * 2, 90, 90);
        path.CloseFigure();
        using var brush = new LinearGradientBrush(new PointF(4, 4), new PointF(104, 104), Color.Black, Color.Black)
        {
            InterpolationColors = new ColorBlend
            {
                Colors = [Color.FromArgb(0x4F, 0x46, 0xE5), Color.FromArgb(0x7C, 0x3A, 0xED), Color.FromArgb(0xC0, 0x26, 0xD3)],
                Positions = [0f, 0.55f, 1f],
            },
        };
        g.FillPath(brush, path);
        using var glow = new SolidBrush(Color.FromArgb(0x1F, 255, 255, 255));
        g.FillEllipse(glow, 54 - 29, 54 - 29, 58, 58);
    }

    var white = background ? Color.White : Color.FromArgb(0x4F, 0x46, 0xE5);
    using var pen = new Pen(white, 7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
    g.DrawArc(pen, 54 - 22, 54 - 22, 44, 44, -40, 320);
    g.DrawLines(pen, [new PointF(43.5f, 55f), new PointF(51f, 62.5f), new PointF(65f, 47f)]);
    using var dot = new SolidBrush(Color.FromArgb(0xFD, 0xE6, 0x8A));
    g.FillEllipse(dot, 65.2f - 4.6f, 35f - 4.6f, 9.2f, 9.2f);
    return bmp;
}

byte[] Png(Bitmap b)
{
    using var ms = new MemoryStream();
    b.Save(ms, ImageFormat.Png);
    return ms.ToArray();
}

// Multi-resolution .ico (PNG compressed entries)
int[] sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256];
var images = sizes.Select(s => { using var b = Render(s); return Png(b); }).ToList();
using (var fs = File.Create(Path.Combine(outDir, "Taskunja.ico")))
using (var w = new BinaryWriter(fs))
{
    w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
    var offset = 6 + 16 * sizes.Length;
    for (var i = 0; i < sizes.Length; i++)
    {
        w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
        w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
        w.Write((byte)0); w.Write((byte)0);
        w.Write((short)1); w.Write((short)32);
        w.Write(images[i].Length); w.Write(offset);
        offset += images[i].Length;
    }
    foreach (var img in images) w.Write(img);
}

foreach (var (name, size) in new[] { ("Logo.png", 256), ("Logo44.png", 44), ("Logo150.png", 150) })
{
    using var b = Render(size);
    File.WriteAllBytes(Path.Combine(outDir, name), Png(b)); // GDI+ Save() fails on long paths
}
Console.WriteLine($"Icons written to {Path.GetFullPath(outDir)}");
