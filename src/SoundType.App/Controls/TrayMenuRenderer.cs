using System.Drawing;
using System.Windows.Forms;

namespace SoundType.App.Controls;

/// <summary>One palette for the notification icon, sidebar menu and mix submenus.</summary>
internal sealed class TrayMenuRenderer : ToolStripProfessionalRenderer
{
    private static readonly Color Surface = Color.FromArgb(19, 29, 43);
    private static readonly Color Edge = Color.FromArgb(54, 71, 90);
    private static readonly Color Accent = Color.FromArgb(103, 238, 194);

    public static ToolStripMenuItem Dynamic(string label, Action<ToolStripItemCollection> populate)
    {
        ToolStripMenuItem menu = new(label);
        Style(menu.DropDown);
        menu.DropDownItems.Add("…"); // WinForms needs an item to display the submenu arrow.
        menu.DropDownOpening += (_, _) =>
        {
            while (menu.DropDownItems.Count > 0) menu.DropDownItems[0].Dispose();
            populate(menu.DropDownItems);
        };
        return menu;
    }

    public static void SetIcon(ToolStripItem item, Symbol kind)
    {
        if (SystemInformation.HighContrast) return;
        Glyph glyph = new() { Kind = kind, Size = 32, Foreground = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(154, 222, 219)) };
        glyph.Measure(new(32, 32));
        glyph.Arrange(new(0, 0, 32, 32));
        Render(item, glyph);
    }

    public static void SetImage(ToolStripItem item, System.Windows.Media.ImageSource image)
    {
        if (SystemInformation.HighContrast) return;
        System.Windows.Media.DrawingVisual visual = new();
        using (var context = visual.RenderOpen())
            context.DrawImage(image, new(0, 0, 32, 32));
        Render(item, visual);
    }

    // WinForms needs a GDI+ bitmap. Render our WPF vectors at 2x for high-DPI tray menus.
    private static void Render(ToolStripItem item, System.Windows.Media.Visual visual)
    {
        var target = new System.Windows.Media.Imaging.RenderTargetBitmap(32, 32, 96, 96,
            System.Windows.Media.PixelFormats.Pbgra32);
        target.Render(visual);
        var bitmap = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        var bits = bitmap.LockBits(new(0, 0, 32, 32), System.Drawing.Imaging.ImageLockMode.WriteOnly, bitmap.PixelFormat);
        try { target.CopyPixels(System.Windows.Int32Rect.Empty, bits.Scan0, bits.Stride * 32, bits.Stride); }
        finally { bitmap.UnlockBits(bits); }
        var previous = item.Image;
        item.Image = bitmap;
        if (previous is null) item.Disposed += ReleaseImage;
        previous?.Dispose();
    }

    private static void ReleaseImage(object? sender, EventArgs e)
    {
        if (sender is ToolStripItem item) item.Image?.Dispose();
    }

    public static void Style(ToolStripDropDown menu)
    {
        if (SystemInformation.HighContrast) return;
        menu.Renderer = new TrayMenuRenderer();
        menu.BackColor = Surface;
        menu.ForeColor = Color.WhiteSmoke;
        menu.Padding = new Padding(4, 6, 4, 6);
        menu.ItemAdded += (_, e) =>
        {
            if (e.Item is ToolStripMenuItem item)
                item.Padding = new Padding(6, 6, 8, 6);
        };
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Surface);

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using Pen edge = new(Edge);
        e.Graphics.DrawRectangle(edge, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled) return;
        using SolidBrush selected = new(Color.FromArgb(29, 69, 68));
        var smoothing = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        e.Graphics.FillRoundedRectangle(selected, new Rectangle(2, 1, e.Item.Width - 4, e.Item.Height - 2), new Size(6, 6));
        e.Graphics.SmoothingMode = smoothing;
    }

    protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
    {
        // The non-interactive title still uses the full-color app mark.
        if (e.Item.Name == "brand" && e.Image is not null)
            e.Graphics.DrawImage(e.Image, e.ImageRectangle);
        else
            base.OnRenderItemImage(e);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        var color = !e.Item.Enabled ? Color.FromArgb(161, 182, 203) :
            e.Item.Selected || e.Item is ToolStripMenuItem { Checked: true } ? Accent : Color.WhiteSmoke;
        var bounds = new Rectangle(e.TextRectangle.Left, 0, e.TextRectangle.Width, e.Item.Height);
        var format = (e.TextFormat & ~TextFormatFlags.Bottom) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, bounds, color, format);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Accent;
        base.OnRenderArrow(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using Pen edge = new(Edge);
        e.Graphics.DrawLine(edge, 9, e.Item.Height / 2, e.Item.Width - 9, e.Item.Height / 2);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var box = e.ImageRectangle;
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using Pen check = new(Accent, Math.Max(2, box.Width / 7f))
        {
            StartCap = System.Drawing.Drawing2D.LineCap.Round,
            EndCap = System.Drawing.Drawing2D.LineCap.Round,
            LineJoin = System.Drawing.Drawing2D.LineJoin.Round
        };
        e.Graphics.DrawLines(check, new PointF[]
        {
            new(box.Left + box.Width * 0.13f, box.Top + box.Height * 0.52f),
            new(box.Left + box.Width * 0.39f, box.Top + box.Height * 0.77f),
            new(box.Left + box.Width * 0.88f, box.Top + box.Height * 0.22f)
        });
    }
}
