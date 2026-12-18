using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace GameBooster.App;

/// <summary>Draws simple round "G" icons so no binary assets are needed.</summary>
internal static class TrayIcons
{
    public static readonly Icon Idle = Make(Color.FromArgb(110, 110, 120));
    public static readonly Icon Countdown = Make(Color.FromArgb(230, 140, 20));
    public static readonly Icon Active = Make(Color.FromArgb(30, 170, 80));
    public static readonly Icon Berserk = Make(Color.FromArgb(210, 30, 40));

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    private static Icon Make(Color color)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, 1, 1, 30, 30);
            using var font = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("G", font, Brushes.White, new RectangleF(0, 1, 32, 32), sf);
        }
        var h = bmp.GetHicon();
        var icon = (Icon)Icon.FromHandle(h).Clone();
        DestroyIcon(h);
        return icon;
    }
}
