using System.Runtime.InteropServices;
using SD = System.Drawing;
using WF = System.Windows.Forms;

namespace GlukoWidget;

/// <summary>Ikona v oznamovací oblasti (u hodin), která přímo ukazuje číslo glukózy v barvě pásma.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly WF.NotifyIcon _icon = new();
    private readonly WF.ContextMenuStrip _menu = new();
    private IntPtr _hIcon;
    private string _lastKey = "";

    public Func<IEnumerable<MenuSpec>>? MenuFactory { get; set; }
    public Action? Clicked { get; set; }

    private static readonly string[] Fonts =
    {
        "Bahnschrift SemiBold SemiConden", "Bahnschrift SemiBold Condensed", "Segoe UI Semibold", "Segoe UI",
    };

    public TrayIcon()
    {
        _menu.Opening += (_, e) =>
        {
            if (MenuFactory == null) { e.Cancel = true; return; }
            MenuSpec.Fill(_menu, MenuFactory());
            e.Cancel = false;
        };
        _icon.ContextMenuStrip = _menu;
        _icon.MouseClick += (_, e) => { if (e.Button == WF.MouseButtons.Left) Clicked?.Invoke(); };
        _icon.Text = "Gluko Widget";
        Render("…", SD.Color.Gray);
    }

    public bool Visible
    {
        get => _icon.Visible;
        set => _icon.Visible = value;
    }

    public void Update(DisplayState st)
    {
        string text = st.HasValue ? st.Value : "--";
        var c = SD.Color.FromArgb(st.Color.A, st.Color.R, st.Color.G, st.Color.B);
        string key = text + "|" + c.ToArgb();
        if (key != _lastKey) Render(text, c);
        _lastKey = key;

        string tip = st.HasValue
            ? $"{st.Name}: {st.Value} {st.Unit} {st.Arrow}\n{st.LastTime} ({st.Ago})"
            : st.Name;
        if (st.Error != null) tip += "\n⚠ " + st.Error;
        _icon.Text = tip.Length > 127 ? tip[..127] : tip;
    }

    /// <summary>Vykreslí text do ikony (také použito pro náhled v ukázkovém režimu).</summary>
    public static SD.Bitmap RenderBitmap(string text, SD.Color color, int size)
    {
        var bmp = new SD.Bitmap(size, size);
        using var g = SD.Graphics.FromImage(bmp);
        g.Clear(SD.Color.Transparent);
        g.TextRenderingHint = SD.Text.TextRenderingHint.AntiAliasGridFit;
        g.SmoothingMode = SD.Drawing2D.SmoothingMode.AntiAlias;

        var fmt = SD.StringFormat.GenericTypographic;
        SD.Font? best = null;
        var families = new List<SD.FontFamily>();
        try
        {
            foreach (var name in Fonts)
            {
                SD.FontFamily fam;
                try { fam = new SD.FontFamily(name); } catch { continue; }
                families.Add(fam);
                for (float fs = size * 1.15f; fs >= 5; fs -= 0.5f)
                {
                    var f = new SD.Font(fam, fs, SD.FontStyle.Regular, SD.GraphicsUnit.Pixel);
                    var sz = g.MeasureString(text, f, SD.PointF.Empty, fmt);
                    if (sz.Width <= size + 0.5f)
                    {
                        if (best == null || f.Size > best.Size * 1.12f) { best?.Dispose(); best = f; }
                        else f.Dispose();
                        break;
                    }
                    f.Dispose();
                }
            }
            best ??= new SD.Font("Segoe UI", size * 0.5f, SD.GraphicsUnit.Pixel);

            var size2 = g.MeasureString(text, best, SD.PointF.Empty, fmt);
            // svislé vycentrování podle výšky číslic (ne celého řádku)
            float ascentPx = best.Size * best.FontFamily.GetCellAscent(best.Style) / best.FontFamily.GetEmHeight(best.Style);
            float digitH = best.Size * 0.72f;
            float y = (size - digitH) / 2f - (ascentPx - digitH);
            float x = (size - size2.Width) / 2f;
            using var brush = new SD.SolidBrush(color);
            g.DrawString(text, best, brush, x, y, fmt);
            best.Dispose();
            return bmp;
        }
        finally
        {
            foreach (var f in families) f.Dispose();
        }
    }

    private void Render(string text, SD.Color color)
    {
        int size = Math.Max(16, WF.SystemInformation.SmallIconSize.Width);
        using var bmp = RenderBitmap(text, color, size);
        IntPtr h = bmp.GetHicon();
        var old = _hIcon;
        _icon.Icon = SD.Icon.FromHandle(h);
        _hIcon = h;
        if (old != IntPtr.Zero) DestroyIcon(old);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        if (_hIcon != IntPtr.Zero) DestroyIcon(_hIcon);
        _hIcon = IntPtr.Zero;
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
