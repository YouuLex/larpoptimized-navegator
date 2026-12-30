namespace LarpOptimized;

// Lista bajo la barra de direcciones. Nunca toma el foco: se sigue escribiendo en la barra.
internal sealed class SuggestionList : Form
{
    private const string StarGlyph = "\uE735";
    private const string HistoryGlyph = "\uE81C";
    private readonly Font _iconFont = new("Segoe MDL2 Assets", 9.5f);
    private IReadOnlyList<Suggestion> _items = [];
    private Theme _theme = Theme.All[0];
    private int _rowHeight = 30;
    private int _selected = -1; // Elegida con las flechas: es la que abre Enter.
    private int _hover = -1;    // Bajo el ratón: solo se resalta, para que Enter no sorprenda.

    public SuggestionList()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        SetStyle(ControlStyles.Selectable, false);
    }

    public event Action<Suggestion>? Chosen;

    public Suggestion? Selected => Visible && _selected >= 0 ? _items[_selected] : null;

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
            return parameters;
        }
    }

    public void Present(IReadOnlyList<Suggestion> items, Rectangle anchor, Theme theme, Form owner)
    {
        _items = items;
        _theme = theme;
        _selected = _hover = -1;
        _rowHeight = owner.LogicalToDeviceUnits(30);
        BackColor = theme.Toolbar;
        Font = owner.Font;
        Bounds = new Rectangle(anchor.Left, anchor.Bottom + 2, anchor.Width, items.Count * _rowHeight + 2);
        if (!Visible) Show(owner);
        Invalidate();
    }

    // Pasar de la última vuelve a "ninguna", es decir, a lo que se había escrito.
    public void Step(int step)
    {
        var slots = _items.Count + 1;
        _selected = (_selected + 1 + step + slots) % slots - 1;
        _hover = -1;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        const TextFormatFlags Flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
            | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        var graphics = e.Graphics;
        for (var i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            var row = new Rectangle(1, 1 + i * _rowHeight, Width - 2, _rowHeight);
            if (i == _selected || i == _hover)
            {
                using var fill = new SolidBrush(_theme.Field);
                graphics.FillRectangle(fill, row);
            }

            var icon = new Rectangle(row.X, row.Y, _rowHeight + 4, row.Height);
            TextRenderer.DrawText(graphics, item.Favorite ? StarGlyph : HistoryGlyph, _iconFont, icon,
                item.Favorite ? _theme.Logo : _theme.Muted, Flags | TextFormatFlags.HorizontalCenter);

            var address = Suggestions.Bare(item.Url).TrimEnd('/');
            var titleWidth = (row.Right - icon.Right) * 55 / 100;
            var title = new Rectangle(icon.Right, row.Y, titleWidth, row.Height);
            TextRenderer.DrawText(graphics, item.Title.Length > 0 ? item.Title : address, Font, title, _theme.Text, Flags);
            var rest = new Rectangle(title.Right + 8, row.Y, row.Right - title.Right - 16, row.Height);
            TextRenderer.DrawText(graphics, address, Font, rest, _theme.Muted, Flags);
        }

        using var border = new Pen(_theme.Muted);
        graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }

    private int RowAt(int y)
    {
        var row = (y - 1) / _rowHeight;
        return y >= 1 && row < _items.Count ? row : -1;
    }

    private void Hover(int row)
    {
        if (row == _hover) return;

        _hover = row;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Hover(RowAt(e.Y));
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Hover(-1);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        var row = RowAt(e.Y);
        if (e.Button == MouseButtons.Left && row >= 0) Chosen?.Invoke(_items[row]);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) // WM_MOUSEACTIVATE: el clic no activa la ventana.
        {
            m.Result = 3; // MA_NOACTIVATE
            return;
        }

        base.WndProc(ref m);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _iconFont.Dispose();
        base.Dispose(disposing);
    }
}
