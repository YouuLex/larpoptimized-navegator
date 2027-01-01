using System.Runtime.InteropServices;

namespace LarpOptimized;

// Cierre de los menús como en otros navegadores: con el mismo botón o con un clic fuera.
internal sealed partial class MainForm
{
    private readonly System.Windows.Forms.Timer _outsideTimer = new() { Interval = 30 };
    private Control? _menuOwner;   // Botón bajo el que está abierto el menú.
    private Control? _dismissedBy; // Botón cuyo menú acaba de cerrar el clic en curso.
    private bool _mouseWasDown;

    private ContextMenuStrip[] Menus =>
        [_menu, _shieldMenu, _translateMenu, _tabMenu, _keyMenu, _homeMenu, _memoryMenu];

    // El foco sale de la página antes de abrir: si no, las teclas (Esc, flechas) se quedan en la web.
    private void ShowUnder(ContextMenuStrip menu, Control button)
    {
        button.Focus();
        _menuOwner = button;
        menu.Show(button, new Point(button.Width, button.Height), ToolStripDropDownDirection.BelowLeft);
    }

    private void WatchMenus()
    {
        foreach (var menu in Menus)
        {
            menu.Opened += (_, _) => StartWatching();
            menu.Closing += (_, e) =>
            {
                // El clic en el propio botón cierra el menú y después llega al botón: no debe reabrirlo.
                if (e.CloseReason == ToolStripDropDownCloseReason.AppClicked && MouseButtons == MouseButtons.Left
                    && _menuOwner is { } owner && IsUnderMouse(owner))
                {
                    _dismissedBy = owner;
                }
            };
        }

        _suggestions.VisibleChanged += (_, _) =>
        {
            if (_suggestions.Visible) StartWatching();
        };
        _outsideTimer.Tick += (_, _) => CloseOnOutsideClick();
    }

    private void StartWatching()
    {
        if (_outsideTimer.Enabled) return;

        _mouseWasDown = true; // Hay que soltar antes de contar un clic nuevo.
        _outsideTimer.Start();
    }

    // La página se dibuja en otro proceso y sus clics no llegan a WinForms: se mira el ratón
    // mientras haya algo abierto.
    private void CloseOnOutsideClick()
    {
        var open = Menus.Where(menu => menu.Visible).ToList();
        if (open.Count == 0 && !_suggestions.Visible)
        {
            _outsideTimer.Stop();
            return;
        }

        var down = (GetAsyncKeyState(1) | GetAsyncKeyState(2) | GetAsyncKeyState(4)) < 0;
        var pressed = down && !_mouseWasDown;
        _mouseWasDown = down;
        if (!pressed) return;

        var point = Cursor.Position;
        if (open.Any(menu => Covers(menu, point))) return;
        if (open.Count > 0 && _menuOwner is { } owner && IsUnderMouse(owner)) return;
        if (_suggestions.Visible && (_suggestions.Bounds.Contains(point) || IsUnderMouse(_addressBox))) return;

        var onPage = IsUnderMouse(_content);
        CloseMenus();
        if (onPage) BeginInvoke(() => _active?.View.Focus());
    }

    private static bool Covers(ToolStripDropDown menu, Point point) =>
        menu.Bounds.Contains(point)
        || menu.Items.OfType<ToolStripDropDownItem>()
            .Any(item => item.HasDropDownItems && item.DropDown.Visible && Covers(item.DropDown, point));

    private static bool IsUnderMouse(Control control) =>
        control.RectangleToScreen(control.ClientRectangle).Contains(Cursor.Position);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);
}
