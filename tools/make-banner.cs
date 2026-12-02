#:package System.Drawing.Common@10.0.0
#:property TargetFramework=net10.0-windows

// Composes docs/platforms.png from the real renderings: Windows window + Android phone.
// Run:  dotnet run tools/make-banner.cs -- docs
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

var docs = args.Length > 0 ? args[0] : "docs";
Image Load(string name) => Image.FromStream(new MemoryStream(File.ReadAllBytes(Path.Combine(docs, "screenshots", name))));

const int W = 1800, H = 960;
using var canvas = new Bitmap(W, H, PixelFormat.Format32bppArgb);
using var g = Graphics.FromImage(canvas);
g.SmoothingMode = SmoothingMode.AntiAlias;
g.InterpolationMode = InterpolationMode.HighQualityBicubic;
g.PixelOffsetMode = PixelOffsetMode.HighQuality;
g.CompositingQuality = CompositingQuality.HighQuality;

using (var bg = new LinearGradientBrush(new Point(0, 0), new Point(W, H), Color.Black, Color.Black)
{
    InterpolationColors = new ColorBlend
    {
        Colors = [Color.FromArgb(0x31, 0x2E, 0x81), Color.FromArgb(0x6D, 0x28, 0xD9), Color.FromArgb(0xC0, 0x26, 0xD3)],
        Positions = [0f, 0.55f, 1f],
    },
})
    g.FillRectangle(bg, 0, 0, W, H);

GraphicsPath Rounded(RectangleF r, float radius)
{
    var p = new GraphicsPath();
    var d = radius * 2;
    p.AddArc(r.X, r.Y, d, d, 180, 90);
    p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
    p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
    p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
    p.CloseFigure();
    return p;
}

void Shadow(RectangleF r, float radius)
{
    for (var i = 18; i > 0; i -= 2)
    {
        using var path = Rounded(new RectangleF(r.X - i + 6, r.Y - i + 14, r.Width + 2 * i, r.Height + 2 * i), radius + i);
        using var b = new SolidBrush(Color.FromArgb(10, 0, 0, 0));
        g.FillPath(b, path);
    }
}

void DrawClipped(Image img, RectangleF r, float radius)
{
    using var path = Rounded(r, radius);
    var state = g.Save();
    g.SetClip(path);
    g.DrawImage(img, r);
    g.Restore(state);
}

// Windows window
using var win = Load("windows-detail-dark.png");
var winW = 1200f;
var winRect = new RectangleF(70, 90, winW, winW * win.Height / win.Width);
Shadow(winRect, 12);
DrawClipped(win, winRect, 12);
using (var border = new Pen(Color.FromArgb(70, 255, 255, 255), 1.5f))
using (var path = Rounded(winRect, 12)) g.DrawPath(border, path);

// Android phone
using var phone = Load("today.png");
var phoneH = 740f;
var phoneW = phoneH * phone.Width / phone.Height;
var bezel = 12f;
var phoneRect = new RectangleF(W - phoneW - 2 * bezel - 90, 70, phoneW + 2 * bezel, phoneH + 2 * bezel);
Shadow(phoneRect, 46);
using (var body = Rounded(phoneRect, 46))
using (var b = new SolidBrush(Color.FromArgb(0x0B, 0x0B, 0x0F))) g.FillPath(b, body);
DrawClipped(phone, new RectangleF(phoneRect.X + bezel, phoneRect.Y + bezel, phoneW, phoneH), 36);
using (var border = new Pen(Color.FromArgb(80, 255, 255, 255), 1.5f))
using (var path = Rounded(phoneRect, 46)) g.DrawPath(border, path);

// Platform captions
using var font = new Font("Segoe UI Semibold", 22f, GraphicsUnit.Pixel);
using var white = new SolidBrush(Color.FromArgb(235, 255, 255, 255));
g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
g.DrawString("Windows 10 / 11", font, white, winRect.X + 4, winRect.Bottom + 18);
var android = "Android 8+";
var size = g.MeasureString(android, font);
g.DrawString(android, font, white, phoneRect.X + (phoneRect.Width - size.Width) / 2, phoneRect.Bottom + 14);

using var ms = new MemoryStream();
canvas.Save(ms, ImageFormat.Png);
File.WriteAllBytes(Path.Combine(docs, "platforms.png"), ms.ToArray());
Console.WriteLine("docs/platforms.png written");
