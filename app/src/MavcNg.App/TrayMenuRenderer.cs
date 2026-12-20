using System.Windows;
using System.Windows.Media;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace MavcNg.App;

/// <summary>
/// Draws the tray icon's menu in the app's own theme: the colours come from the theme brushes at paint time, so a change of
/// theme or accent shows the next time the menu opens. Flat surface, a 1 px line, rounded hover, accent tick, like the app's
/// dropdowns.
/// </summary>
internal sealed class TrayMenuRenderer : WinForms.ToolStripProfessionalRenderer
{
    private sealed class NoColours : WinForms.ProfessionalColorTable
    {
        public override Drawing.Color ToolStripDropDownBackground => Colour("BrushSurface");
        public override Drawing.Color ImageMarginGradientBegin => Colour("BrushSurface");
        public override Drawing.Color ImageMarginGradientMiddle => Colour("BrushSurface");
        public override Drawing.Color ImageMarginGradientEnd => Colour("BrushSurface");
        public override Drawing.Color MenuBorder => Colour("BrushLine");
    }

    public TrayMenuRenderer() : base(new NoColours())
    {
        RoundedEdges = false;
    }

    private static Drawing.Color Colour(string key)
    {
        if (System.Windows.Application.Current?.Resources[key] is SolidColorBrush brush)
        {
            System.Windows.Media.Color c = brush.Color;
            return Drawing.Color.FromArgb(c.A, c.R, c.G, c.B);
        }
        return Drawing.Color.Gray;
    }

    /// <summary>Applies the look to the tray menu's items: spacing, font and the check column.</summary>
    public static void Style(WinForms.ToolStripDropDown menu)
    {
        menu.Font = new Drawing.Font("Segoe UI", 9.75f);
        menu.Padding = new WinForms.Padding(4);
        if (menu is WinForms.ToolStripDropDownMenu dropdown)
        {
            dropdown.ShowImageMargin = false;
            dropdown.ShowCheckMargin = true;
        }
    }

    protected override void OnRenderToolStripBackground(WinForms.ToolStripRenderEventArgs e)
    {
        using var brush = new Drawing.SolidBrush(Colour("BrushSurface"));
        e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(WinForms.ToolStripRenderEventArgs e)
    {
        using var pen = new Drawing.Pen(Colour("BrushLine"));
        var bounds = new Drawing.Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        e.Graphics.DrawRectangle(pen, bounds);
    }

    protected override void OnRenderImageMargin(WinForms.ToolStripRenderEventArgs e)
    {
        // No separate margin column: the whole menu is one surface.
    }

    protected override void OnRenderMenuItemBackground(WinForms.ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled) return;
        var area = new Drawing.Rectangle(2, 1, e.Item.Width - 4, e.Item.Height - 2);
        e.Graphics.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = Rounded(area, 6);
        using var brush = new Drawing.SolidBrush(Colour("BrushControlHover"));
        e.Graphics.FillPath(brush, path);
    }

    protected override void OnRenderItemText(WinForms.ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = Colour(e.Item.Enabled ? "BrushText" : "BrushMuted");
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(WinForms.ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Colour(e.Item.Enabled ? "BrushMuted" : "BrushLine");
        base.OnRenderArrow(e);
    }

    protected override void OnRenderItemCheck(WinForms.ToolStripItemImageRenderEventArgs e)
    {
        Drawing.Rectangle box = e.ImageRectangle;
        float cx = box.Left + box.Width / 2f, cy = box.Top + box.Height / 2f;
        e.Graphics.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var pen = new Drawing.Pen(Colour("BrushAccentText"), 1.8f) { StartCap = Drawing.Drawing2D.LineCap.Round, EndCap = Drawing.Drawing2D.LineCap.Round, LineJoin = Drawing.Drawing2D.LineJoin.Round };
        e.Graphics.DrawLines(pen, new[] { new Drawing.PointF(cx - 4, cy), new Drawing.PointF(cx - 1, cy + 3), new Drawing.PointF(cx + 4, cy - 3) });
    }

    protected override void OnRenderSeparator(WinForms.ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Drawing.Pen(Colour("BrushLine"));
        int y = e.Item.Height / 2;
        e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
    }

    private static Drawing.Drawing2D.GraphicsPath Rounded(Drawing.Rectangle r, int radius)
    {
        int d = radius * 2;
        var path = new Drawing.Drawing2D.GraphicsPath();
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
