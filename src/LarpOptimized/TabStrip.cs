using System.Drawing.Drawing2D;

namespace LarpOptimized;

// Barra de pestañas dibujada a mano: las pestañas se encogen y cada una tiene sus botones.
internal sealed class TabStrip : Control
{
    private const string CloseGlyph = "\uE8BB";
    private const string PlusGlyph = "\uE710";
    private const string SpeakerGlyph = "\uE767";
    private const string MutedGlyph = "\uE74F";
    private const string GlobeGlyph = "\uE774";

    private readonly IReadOnlyList<BrowserTab> _tabs;
    private readonly ToolTip _toolTip = new();
    private readonly Font _smallIcons = new("Segoe MDL2 Assets", 7.5f);
    private readonly Font _icons = new("Segoe MDL2 Assets", 10f);
    private Theme _theme = Theme.All[0];
    private Point _mouse = new(-1, -1);
    private int _hovered = -1;

    public TabStrip(IReadOnlyList<BrowserTab> tabs)
    {
        _tabs = tabs;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Dock = DockStyle.Top;
        Height = 40;
    }

    public event Action<BrowserTab>? TabSelected;
    public event Action<BrowserTab>? TabClosed;
    public event Action<BrowserTab>? MuteClicked;
    public event Action? NewTabClicked;

    public void SetTheme(Theme theme)
    {
        _theme = theme;
        BackColor = theme.Strip;
        Invalidate();
    }

    private int Scaled(int value) => LogicalToDeviceUnits(value);

    private int TabWidth => _tabs.Count == 0
        ? 0
        : Math.Max(0, Math.Min(Scaled(240), (Width - Scaled(46)) / _tabs.Count));

    private Rectangle TabBounds(int index) =>
        new(Scaled(6) + index * TabWidth, Scaled(6), TabWidth, Height - Scaled(6));

    private Rectangle CloseBounds(Rectangle tab) =>
        new(tab.Right - Scaled(26), tab.Top + (tab.Height - Scaled(20)) / 2, Scaled(20), Scaled(20));

    private Rectangle MuteBounds(Rectangle tab) =>
        new(tab.Left + Scaled(30), tab.Top + (tab.Height - Scaled(20)) / 2, Scaled(20), Scaled(20));

    private Rectangle PlusBounds =>
        new(Scaled(10) + _tabs.Count * TabWidth, Scaled(9), Scaled(28), Scaled(28));

    private bool ShowsClose(BrowserTab tab) => TabWidth >= Scaled(tab.IsActive ? 40 : 80);

    private bool ShowsSpeaker(BrowserTab tab) => (tab.IsPlayingAudio || tab.IsMuted) && TabWidth >= Scaled(100);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        for (var i = 0; i < _tabs.Count; i++)
        {
            var tab = _tabs[i];
            var bounds = TabBounds(i);
            var highlighted = tab.IsActive || i == _hovered;

            if (highlighted && bounds.Width > 0)
            {
                using var path = RoundedTop(bounds, Scaled(10));
                using var fill = new SolidBrush(tab.IsActive ? _theme.Toolbar : _theme.Hover);
                g.FillPath(fill, path);
            }
            else if (i > 0 && !_tabs[i - 1].IsActive && i - 1 != _hovered)
            {
                using var line = new Pen(Color.FromArgb(70, _theme.Muted));
                g.DrawLine(line, bounds.Left, bounds.Top + Scaled(9), bounds.Left, bounds.Bottom - Scaled(9));
            }

            DrawContent(g, tab, bounds);
        }

        DrawButton(g, PlusBounds, PlusGlyph, _icons);
    }

    private void DrawContent(Graphics g, BrowserTab tab, Rectangle bounds)
    {
        var left = bounds.Left + Scaled(10);
        var right = bounds.Right - Scaled(ShowsClose(tab) ? 28 : 6);

        if (bounds.Width >= Scaled(60))
        {
            var icon = new Rectangle(left, bounds.Top + (bounds.Height - Scaled(16)) / 2, Scaled(16), Scaled(16));
            if (tab.IsLoading)
            {
                using var dot = new SolidBrush(_theme.Logo);
                g.FillEllipse(dot, Rectangle.Inflate(icon, -Scaled(4), -Scaled(4)));
            }
            else if (tab.Icon is not null)
            {
                g.DrawImage(tab.Icon, icon);
            }
            else
            {
                DrawText(g, GlobeGlyph, _icons, Rectangle.Inflate(icon, Scaled(3), Scaled(3)), _theme.Muted, true);
            }

            left += Scaled(22);
        }

        if (ShowsSpeaker(tab))
        {
            DrawButton(g, MuteBounds(bounds), tab.IsMuted ? MutedGlyph : SpeakerGlyph, _icons);
            left += Scaled(22);
        }

        if (right > left)
        {
            DrawText(
                g,
                tab.IsSuspended ? "zZ " + tab.Title : tab.Title,
                Font,
                Rectangle.FromLTRB(left, bounds.Top, right, bounds.Bottom),
                tab.IsSuspended ? _theme.Muted : _theme.Text,
                false);
        }

        if (ShowsClose(tab)) DrawButton(g, CloseBounds(bounds), CloseGlyph, _smallIcons);
    }

    private static void DrawText(Graphics g, string text, Font font, Rectangle bounds, Color color, bool centered) =>
        TextRenderer.DrawText(g, text, font, bounds, color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix
            | (centered ? TextFormatFlags.HorizontalCenter : TextFormatFlags.EndEllipsis));

    private void DrawButton(Graphics g, Rectangle bounds, string glyph, Font font)
    {
        if (bounds.Contains(_mouse))
        {
            using var fill = new SolidBrush(Color.FromArgb(40, _theme.Text));
            g.FillEllipse(fill, bounds);
        }

        DrawText(g, glyph, font, bounds, _theme.Text, true);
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
        var bounds = TabBounds(index);

        if (e.Button == MouseButtons.Middle
            || (e.Button == MouseButtons.Left && ShowsClose(tab) && CloseBounds(bounds).Contains(e.Location)))
        {
            TabClosed?.Invoke(tab);
        }
        else if (e.Button == MouseButtons.Left && ShowsSpeaker(tab) && MuteBounds(bounds).Contains(e.Location))
        {
            MuteClicked?.Invoke(tab);
        }
        else if (e.Button == MouseButtons.Left)
        {
            TabSelected?.Invoke(tab);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _toolTip.Dispose();
            _smallIcons.Dispose();
            _icons.Dispose();
        }

        base.Dispose(disposing);
    }
}
