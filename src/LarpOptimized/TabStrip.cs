using System.Drawing.Drawing2D;

namespace LarpOptimized;

// Barra de pestañas dibujada a mano. Las pestañas se encogen para verse todas: primero pierden
// el título y quedan solo con el icono. Solo si ni así caben, la barra se desplaza con la rueda.
internal sealed class TabStrip : Control
{
    private const string CloseGlyph = "\uE8BB";
    private const string PlusGlyph = "\uE710";
    private const string SpeakerGlyph = "\uE767";
    private const string MutedGlyph = "\uE74F";
    private const string GlobeGlyph = "\uE774";
    private const string ListGlyph = "\uE70D";

    private readonly IReadOnlyList<BrowserTab> _tabs;
    private readonly ToolTip _toolTip = new();
    private readonly Font _smallIcons = new("Segoe MDL2 Assets", 7.5f);
    private readonly Font _icons = new("Segoe MDL2 Assets", 10f);
    private Theme _theme = Theme.All[0];
    private Point _mouse = new(-1, -1);
    private int _hovered = -1;
    private int _scroll;
    private string _help = "";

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
    public event Action? ListClicked;
    public event Action<BrowserTab, Point>? MenuRequested;

    public void SetTheme(Theme theme)
    {
        _theme = theme;
        BackColor = theme.Strip;
        Invalidate();
    }

    private int Scaled(int value) => LogicalToDeviceUnits(value);

    // Con menos ancho que esto por pestaña se pasa a la vista compacta.
    private bool Compact => _tabs.Count > 0 && (Width - Scaled(46)) / _tabs.Count < Scaled(110);

    // Ancho de la pestaña activa y de las demás. La activa conserva sitio para su botón de cerrar.
    private (int Active, int Other) Widths
    {
        get
        {
            var count = Math.Max(1, _tabs.Count);
            if (!Compact)
            {
                var width = Math.Min((Width - Scaled(46)) / count, Scaled(240));
                return (width, width);
            }

            var space = Width - Scaled(78);
            if (space / count >= Scaled(60)) return (space / count, space / count);

            var other = Math.Max(Scaled(12), (space - Scaled(60)) / Math.Max(1, count - 1));
            return (Scaled(60), other);
        }
    }

    private int ActiveIndex
    {
        get
        {
            for (var i = 0; i < _tabs.Count; i++)
            {
                if (_tabs[i].IsActive) return i;
            }

            return -1;
        }
    }

    private int TotalWidth => _tabs.Count == 0 ? 0 : Widths.Other * (_tabs.Count - 1) + Widths.Active;

    private bool Overflows => Compact && TotalWidth > Width - Scaled(78);

    // Zona donde se ven las pestañas; si no caben, quedan fijos los botones de la derecha.
    private Rectangle Viewport =>
        new(Scaled(6), 0, Overflows ? Math.Max(0, Width - Scaled(78)) : TotalWidth, Height);

    private int MaxScroll => Math.Max(0, TotalWidth - Viewport.Width);

    private int Offset => Math.Clamp(_scroll, 0, MaxScroll);

    private int TabLeft(int index)
    {
        var (active, other) = Widths;
        var selected = ActiveIndex;
        return index * other + (selected >= 0 && index > selected ? active - other : 0);
    }

    private Rectangle TabBounds(int index) => new(
        Scaled(6) + TabLeft(index) - Offset,
        Scaled(6),
        index == ActiveIndex ? Widths.Active : Widths.Other,
        Height - Scaled(6));

    // Sin sitio para nada más: solo el icono.
    private bool IconOnly(Rectangle tab) => tab.Width < Scaled(44);

    private bool Wide(Rectangle tab) => tab.Width >= Scaled(110);

    private bool ShowsClose(BrowserTab tab, Rectangle bounds) => Wide(bounds) || (tab.IsActive && !IconOnly(bounds));

    // En las pestañas estrechas solo la activa permite silenciar: en las demás se pulsaría sin querer.
    private bool CanMute(BrowserTab tab, Rectangle bounds) => ShowsSpeaker(tab) && ShowsClose(tab, bounds);

    private Rectangle CloseBounds(Rectangle tab) =>
        new(tab.Right - Scaled(26), tab.Top + (tab.Height - Scaled(20)) / 2, Scaled(20), Scaled(20));

    // En una pestaña estrecha el altavoz ocupa el sitio del icono.
    private Rectangle MuteBounds(Rectangle tab) =>
        new(tab.Left + Scaled(Wide(tab) ? 30 : 6), tab.Top + (tab.Height - Scaled(20)) / 2, Scaled(20), Scaled(20));

    private Rectangle PlusBounds => new(Viewport.Right + Scaled(4), Scaled(9), Scaled(28), Scaled(28));

    private Rectangle ListBounds => Compact
        ? new Rectangle(Viewport.Right + Scaled(36), Scaled(9), Scaled(28), Scaled(28))
        : Rectangle.Empty;

    private static bool ShowsSpeaker(BrowserTab tab) => tab.IsPlayingAudio || tab.IsMuted;

    // Desplaza la barra lo justo para que la pestaña se vea entera.
    public void Reveal(BrowserTab? tab)
    {
        for (var i = 0; i < _tabs.Count; i++)
        {
            if (_tabs[i] != tab) continue;

            var left = TabLeft(i);
            var width = TabBounds(i).Width;
            _scroll = Math.Max(Math.Min(Offset, left), left + width - Viewport.Width);
        }

        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Reveal(_tabs.FirstOrDefault(t => t.IsActive));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var viewport = Viewport;
        g.SetClip(viewport);
        for (var i = 0; i < _tabs.Count; i++)
        {
            var tab = _tabs[i];
            var bounds = TabBounds(i);
            if (bounds.Right < viewport.Left || bounds.Left > viewport.Right) continue;

            var highlighted = tab.IsActive || i == _hovered;

            if (highlighted && bounds.Width > 0)
            {
                using var path = RoundedTop(bounds, Scaled(10));
                using var fill = new SolidBrush(tab.IsActive ? _theme.Toolbar : _theme.Hover);
                g.FillPath(fill, path);
            }
            else if (i > 0 && !_tabs[i - 1].IsActive && i - 1 != _hovered && bounds.Width >= Scaled(30))
            {
                using var line = new Pen(Color.FromArgb(70, _theme.Muted));
                g.DrawLine(line, bounds.Left, bounds.Top + Scaled(9), bounds.Left, bounds.Bottom - Scaled(9));
            }

            DrawContent(g, tab, bounds);
        }

        g.ResetClip();
        DrawButton(g, PlusBounds, PlusGlyph, _icons);
        if (Compact) DrawButton(g, ListBounds, ListGlyph, _icons);
    }

    private void DrawContent(Graphics g, BrowserTab tab, Rectangle bounds)
    {
        var top = bounds.Top + (bounds.Height - Scaled(16)) / 2;

        if (IconOnly(bounds))
        {
            var size = Math.Clamp(bounds.Width - Scaled(4), Scaled(8), Scaled(16));
            var centered = new Rectangle(
                bounds.Left + (bounds.Width - size) / 2, bounds.Top + (bounds.Height - size) / 2, size, size);

            // El altavoz sustituye al icono para encontrar de dónde sale el sonido.
            if (ShowsSpeaker(tab))
            {
                DrawText(g, tab.IsMuted ? MutedGlyph : SpeakerGlyph, _smallIcons,
                    Rectangle.Inflate(centered, Scaled(3), Scaled(3)), _theme.Text, true);
            }
            else
            {
                DrawIcon(g, tab, centered);
            }

            return;
        }

        var left = bounds.Left + Scaled(Wide(bounds) ? 10 : 8);
        var close = ShowsClose(tab, bounds);
        var right = bounds.Right - Scaled(close ? 28 : 4);
        var speaker = CanMute(tab, bounds);

        // En las pestañas anchas el altavoz va junto al icono; en las estrechas, en su lugar.
        if (!speaker || Wide(bounds))
        {
            DrawIcon(g, tab, new Rectangle(left, top, Scaled(16), Scaled(16)));
            left += Scaled(22);
        }

        if (speaker)
        {
            DrawButton(g, MuteBounds(bounds), tab.IsMuted ? MutedGlyph : SpeakerGlyph, _icons);
            left += Scaled(22);
        }

        if (right - left >= Scaled(18))
        {
            DrawText(
                g,
                tab.Title,
                Font,
                Rectangle.FromLTRB(left, bounds.Top, right, bounds.Bottom),
                tab.IsSuspended ? _theme.Muted : _theme.Text,
                false);
        }

        if (close) DrawButton(g, CloseBounds(bounds), CloseGlyph, _smallIcons);
    }

    private void DrawIcon(Graphics g, BrowserTab tab, Rectangle icon)
    {
        if (tab.IsLoading)
        {
            using var dot = new SolidBrush(_theme.Logo);
            g.FillEllipse(dot, Rectangle.Inflate(icon, -icon.Width / 4, -icon.Height / 4));
        }
        else if (tab.Icon is not null)
        {
            g.DrawImage(tab.Icon, icon);
        }
        else
        {
            var font = icon.Width < Scaled(16) ? _smallIcons : _icons;
            DrawText(g, GlobeGlyph, font, Rectangle.Inflate(icon, Scaled(3), Scaled(3)), _theme.Muted, true);
        }
    }

    private static void DrawText(Graphics g, string text, Font font, Rectangle bounds, Color color, bool centered) =>
        TextRenderer.DrawText(g, text, font, bounds, color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping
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
        if (!Viewport.Contains(point)) return -1;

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
        UpdateHover();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!Overflows) return;

        // Una muesca de la rueda avanza una pestaña.
        _scroll = Math.Clamp(Offset - e.Delta * Widths.Other / 120, 0, MaxScroll);
        UpdateHover();
    }

    private void UpdateHover()
    {
        _hovered = IndexAt(_mouse);
        var help = _hovered >= 0 ? _tabs[_hovered].Title + (_tabs[_hovered].IsSuspended ? " (en reposo)" : "")
            : PlusBounds.Contains(_mouse) ? "Nueva pestaña (Ctrl+T)"
            : ListBounds.Contains(_mouse) ? "Buscar pestañas (Ctrl+Shift+A)"
            : "";
        if (help != _help) _toolTip.SetToolTip(this, _help = help);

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

        if (e.Button == MouseButtons.Left && ListBounds.Contains(e.Location))
        {
            ListClicked?.Invoke();
            return;
        }

        var index = IndexAt(e.Location);
        if (index < 0) return;

        var tab = _tabs[index];
        var bounds = TabBounds(index);

        if (e.Button == MouseButtons.Right)
        {
            MenuRequested?.Invoke(tab, e.Location);
        }
        else if (e.Button == MouseButtons.Middle
            || (e.Button == MouseButtons.Left && ShowsClose(tab, bounds) && CloseBounds(bounds).Contains(e.Location)))
        {
            TabClosed?.Invoke(tab);
        }
        else if (e.Button == MouseButtons.Left && CanMute(tab, bounds) && MuteBounds(bounds).Contains(e.Location))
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
