using System.Drawing.Drawing2D;

namespace LarpOptimized;

// Barra de pestañas dibujada a mano: las pestañas se encogen y cada una tiene su botón de cerrar.
internal sealed class TabStrip : Control
{
    private static readonly Color Background = Color.FromArgb(222, 225, 230);
    private static readonly Color Hover = Color.FromArgb(235, 237, 240);
    private static readonly Color Foreground = Color.FromArgb(32, 33, 36);
    private static readonly Color Muted = Color.FromArgb(110, 115, 122);

    private readonly IReadOnlyList<BrowserTab> _tabs;
    private readonly ToolTip _toolTip = new();
    private Point _mouse = new(-1, -1);
    private int _hovered = -1;

    public TabStrip(IReadOnlyList<BrowserTab> tabs)
    {
        _tabs = tabs;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Dock = DockStyle.Top;
        Height = 38;
        BackColor = Background;
    }

    public event Action<BrowserTab>? TabSelected;
    public event Action<BrowserTab>? TabClosed;
    public event Action? NewTabClicked;

    private int Scaled(int value) => LogicalToDeviceUnits(value);

    private int TabWidth => _tabs.Count == 0
        ? 0
        : Math.Min(Scaled(230), (Width - Scaled(44)) / _tabs.Count);

    private Rectangle TabBounds(int index) =>
        new(Scaled(4) + index * TabWidth, Scaled(5), TabWidth, Height - Scaled(5));

    private Rectangle CloseBounds(Rectangle tab) =>
        new(tab.Right - Scaled(24), tab.Top + (tab.Height - Scaled(18)) / 2, Scaled(18), Scaled(18));

    private Rectangle PlusBounds =>
        new(Scaled(8) + _tabs.Count * TabWidth, Scaled(8), Scaled(26), Scaled(26));

    private bool ShowsClose(BrowserTab tab) => TabWidth >= Scaled(tab.IsActive ? 40 : 80);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        for (var i = 0; i < _tabs.Count; i++)
        {
            var tab = _tabs[i];
            var bounds = TabBounds(i);

            if (tab.IsActive || i == _hovered)
            {
                using var path = RoundedTop(bounds, Scaled(9));
                using var fill = new SolidBrush(tab.IsActive ? Color.White : Hover);
                g.FillPath(fill, path);
            }

            var left = bounds.Left + Scaled(10);
            var right = bounds.Right - Scaled(ShowsClose(tab) ? 26 : 6);

            if (tab.Icon is not null && bounds.Width >= Scaled(60))
            {
                g.DrawImage(tab.Icon, left, bounds.Top + (bounds.Height - Scaled(16)) / 2, Scaled(16), Scaled(16));
                left += Scaled(22);
            }

            if (right > left)
            {
                TextRenderer.DrawText(
                    g,
                    tab.IsSuspended ? "zZ " + tab.Title : tab.Title,
                    Font,
                    Rectangle.FromLTRB(left, bounds.Top, right, bounds.Bottom),
                    tab.IsSuspended ? Muted : Foreground,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            if (ShowsClose(tab))
            {
                DrawButton(g, CloseBounds(bounds), "×");
            }
        }

        DrawButton(g, PlusBounds, "+");
    }

    private void DrawButton(Graphics g, Rectangle bounds, string text)
    {
        if (bounds.Contains(_mouse))
        {
            using var fill = new SolidBrush(Color.FromArgb(40, Color.Black));
            g.FillEllipse(fill, bounds);
        }

        TextRenderer.DrawText(g, text, Font, bounds, Foreground,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private static GraphicsPath RoundedTop(Rectangle r, int radius)
    {
        radius = Math.Max(1, Math.Min(radius, r.Width / 2));
        var path = new GraphicsPath();
        path.AddArc(r.Left, r.Top, radius * 2, radius * 2, 180, 90);
        path.AddArc(r.Right - radius * 2, r.Top, radius * 2, radius * 2, 270, 90);
        path.AddLine(r.Right, r.Bottom, r.Left, r.Bottom);
        path.CloseFigure();
        return path;
    }

    private int IndexAt(Point point)
    {
        for (var i = 0; i < _tabs.Count; i++)
        {
            if (TabBounds(i).Contains(point)) return i;
        }

        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _mouse = e.Location;

        var index = IndexAt(e.Location);
        if (index != _hovered)
        {
            _hovered = index;
            _toolTip.SetToolTip(this, index < 0 ? "" : _tabs[index].Title);
        }

        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _mouse = new Point(-1, -1);
        _hovered = -1;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);

        if (e.Button == MouseButtons.Left && PlusBounds.Contains(e.Location))
        {
            NewTabClicked?.Invoke();
            return;
        }

        var index = IndexAt(e.Location);
        if (index < 0) return;

        var tab = _tabs[index];
        var onClose = ShowsClose(tab) && CloseBounds(TabBounds(index)).Contains(e.Location);

        if (e.Button == MouseButtons.Middle || (e.Button == MouseButtons.Left && onClose))
        {
            TabClosed?.Invoke(tab);
        }
        else if (e.Button == MouseButtons.Left)
        {
            TabSelected?.Invoke(tab);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _toolTip.Dispose();
        base.Dispose(disposing);
    }
}
