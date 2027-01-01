using System.Drawing.Drawing2D;
using Microsoft.Web.WebView2.Core;

namespace LarpOptimized;

// Ventana principal: construcción de la interfaz. Las pestañas están en MainForm.Tabs.cs
// y los menús y acciones en MainForm.Actions.cs.
internal sealed partial class MainForm : Form
{
    // Glifos de la fuente de iconos incluida en Windows 10 y 11.
    private const string BackGlyph = "\uE72B";
    private const string ForwardGlyph = "\uE72A";
    private const string ReloadGlyph = "\uE72C";
    private const string StopGlyph = "\uE711";
    private const string HomeGlyph = "\uE80F";
    private const string StarGlyph = "\uE734";
    private const string StarFilledGlyph = "\uE735";
    private const string ShieldGlyph = "\uEA18";
    private const string TranslateGlyph = "\uE8C1";
    private const string DownloadGlyph = "\uE896";
    private const string MenuGlyph = "\uE712";
    private const string LockGlyph = "\uE72E";
    private const string WarningGlyph = "\uE7BA";
    private const string SearchGlyph = "\uE721";
    private const string PageGlyph = "\uE7C3";
    private const string KeyGlyph = "\uE8D7";

    private readonly string _folder = Errors.Folder;
    private readonly Settings _settings;
    private readonly TimeSpan? _suspendOverride;
    private readonly int _showMessage;
    private readonly bool _recovered;
    private readonly List<string> _pendingLinks;
    private readonly int _memoryMb;
    private readonly CancellationTokenSource _closing = new();
    private readonly List<BrowserTab> _tabs = [];
    private readonly Stack<string> _closed = new();
    private readonly TabStrip _strip;
    private readonly Panel _content = new() { Dock = DockStyle.Fill };
    private readonly TableLayoutPanel _toolbar = new();
    private readonly TableLayoutPanel _addressBox = new();
    private readonly TextBox _address = new()
    {
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
        BorderStyle = BorderStyle.None,
        PlaceholderText = "Busca o escribe una dirección",
    };
    private readonly Label _security = new()
    {
        Size = new Size(22, 24),
        Anchor = AnchorStyles.None,
        TextAlign = ContentAlignment.MiddleCenter,
        Margin = new Padding(0, 0, 4, 0),
    };
    private readonly Font _iconFont = new("Segoe MDL2 Assets", 11f);
    private readonly Font _smallIconFont = new("Segoe MDL2 Assets", 9.5f);
    private readonly Font _badgeFont = new("Segoe UI", 7f, FontStyle.Bold);
    private readonly ToolTip _toolTip = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 5000 };
    private readonly Button _back;
    private readonly Button _forward;
    private readonly Button _reload;
    private readonly Button _home;
    private readonly Button _star;
    private readonly Button _key;
    private readonly Button _shield;
    private readonly Button _translate;
    private readonly Button _downloads;
    private readonly Button _menuButton;
    private DataStore? _store;
    private CoreWebView2Environment? _environment;
    private BrowserTab? _active;
    private Theme _theme = Theme.All[0];
    private FormWindowState _stateBeforeFullScreen;
    private Rectangle _boundsBeforeFullScreen;
    private bool _fullScreen;
    private bool _engineFailed;
    private bool _updating;
    private bool _themeIcon;

    public MainForm(TimeSpan? suspendOverride, int showMessage, bool recovered, List<string> links, int memoryMb)
    {
        _suspendOverride = suspendOverride;
        _showMessage = showMessage;
        _recovered = recovered;
        _pendingLinks = links;
        _memoryMb = memoryMb;
        _settings = Settings.Load(_folder);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.5f);
        Text = "LarpOptimized";
        ClientSize = new Size(1150, 720);
        MinimumSize = new Size(560, 380);
        StartPosition = FormStartPosition.CenterScreen;

        _strip = new TabStrip(_tabs);
        _back = CreateButton(BackGlyph, "Atrás (Alt+←)", () => Core?.GoBack());
        _forward = CreateButton(ForwardGlyph, "Adelante (Alt+→)", () => Core?.GoForward());
        _reload = CreateButton(ReloadGlyph, "Recargar (F5)", ReloadOrStop);
        _home = CreateButton(HomeGlyph, "Página de inicio (Alt+Inicio)", GoHome);
        _star = CreateButton(StarGlyph, "Guardar en favoritos (Ctrl+D)", ToggleFavorite);
        _shield = CreateButton(ShieldGlyph, "Bloqueador de anuncios", ShowShieldMenu);
        _translate = CreateButton(TranslateGlyph, "Traducir página", ShowTranslateMenu);
        _downloads = CreateButton(DownloadGlyph, "Descargas (Ctrl+J)", ShowDownloads);
        _menuButton = CreateButton(MenuGlyph, "Menú (Alt+F)", ShowMenu);
        _key = CreateButton(KeyGlyph, "Contraseñas de este sitio", ShowKeyMenu);
        _key.AccessibleName = "Contraseñas de este sitio";
        _key.Size = _star.Size = new Size(30, 28);
        _key.Font = _star.Font = _smallIconFont;
        _key.Visible = false;
        _security.Font = _smallIconFont;
        _shield.Paint += PaintBlockedCount;

        BuildAddressBox();
        BuildToolbar();
        BuildPasswordBar();

        // El orden importa: el último añadido queda arriba del todo.
        Controls.Add(_content);
        Controls.Add(_passwordBar);
        Controls.Add(_toolbar);
        Controls.Add(_strip);
        ResumeLayout(false);
        PerformLayout();

        BuildMenus();
        BuildWindow();
        ApplyTheme(CurrentTheme());

        if (Screen.PrimaryScreen is { } screen)
        {
            var area = screen.WorkingArea;
            // Sin maximizar tampoco debe salirse de la pantalla: los botones de la ventana quedarían fuera.
            var margin = LogicalToDeviceUnits(40);
            Size = new Size(Math.Min(Width, area.Width - margin), Math.Min(Height, area.Height - margin));

            // En pantallas pequeñas (laptops antiguas) se aprovecha todo el espacio.
            if (area.Width < 1280 || area.Height < 800) WindowState = FormWindowState.Maximized;
        }

        _strip.TabSelected += SelectTab;
        _strip.TabClosed += CloseTab;
        _strip.MuteClicked += tab => tab.ToggleMute();
        _strip.NewTabClicked += () => Run(OpenBlankTabAsync);
        _strip.ListClicked += ShowTabList;
        _strip.MenuRequested += ShowTabMenu;
        _address.KeyDown += OnAddressKeyDown;
        BuildSuggestions();
        _timer.Tick += (_, _) => Run(OnTimerAsync);
        Shown += (_, _) => Run(StartAsync);
        FormClosing += (_, _) =>
        {
            _closing.Cancel();
            SaveData();
        };
    }

    private CoreWebView2? Core => _active?.View.CoreWebView2;

    private Button CreateButton(string glyph, string help, Action click)
    {
        var button = new Button
        {
            Text = glyph,
            Font = _iconFont,
            Size = new Size(36, 34),
            Margin = new Padding(1),
            Anchor = AnchorStyles.None,
            FlatStyle = FlatStyle.Flat,
            TabStop = false,
        };
        button.FlatAppearance.BorderSize = 0;
        // Si este mismo clic acaba de cerrar su menú, no se vuelve a abrir.
        button.Click += (_, _) =>
        {
            var dismissed = _dismissedBy == button;
            _dismissedBy = null;
            if (!dismissed) click();
        };
        button.MouseUp += (_, _) => _dismissedBy = null;
        _toolTip.SetToolTip(button, help);
        button.AccessibleName = help; // El texto es un icono: esto es lo que leen los lectores de pantalla.
        return button;
    }

    private void BuildAddressBox()
    {
        _addressBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _addressBox.Height = 34;
        _addressBox.Margin = new Padding(6, 0, 6, 0);
        _addressBox.Padding = new Padding(10, 1, 6, 1);
        _addressBox.ColumnCount = 4;
        _addressBox.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _addressBox.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _addressBox.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _addressBox.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _addressBox.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _addressBox.Controls.Add(_security, 0, 0);
        _addressBox.Controls.Add(_address, 1, 0);
        _addressBox.Controls.Add(_key, 2, 0);
        _addressBox.Controls.Add(_star, 3, 0);
        _addressBox.Paint += PaintAddressBox;
        _addressBox.Resize += (_, _) => _addressBox.Invalidate();
        _addressBox.Click += (_, _) => FocusAddressBar();
        _address.GotFocus += (_, _) => _addressBox.Invalidate();
        _address.LostFocus += (_, _) => _addressBox.Invalidate();

        // Como en otros navegadores: el primer clic selecciona toda la dirección.
        var selectOnClick = false;
        _address.Enter += (_, _) => selectOnClick = true;
        _address.MouseUp += (_, _) =>
        {
            if (selectOnClick && _address.SelectionLength == 0) _address.SelectAll();
            selectOnClick = false;
        };
    }

    private void BuildToolbar()
    {
        Control[] controls = [_back, _forward, _reload, _home, _addressBox, _shield, _translate, _downloads, _menuButton];
        _toolbar.Dock = DockStyle.Top;
        _toolbar.Height = 46;
        _toolbar.Padding = new Padding(5, 4, 5, 5);
        _toolbar.ColumnCount = controls.Length;
        _toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        foreach (var control in controls)
        {
            _toolbar.ColumnStyles.Add(control == _addressBox
                ? new ColumnStyle(SizeType.Percent, 100)
                : new ColumnStyle(SizeType.AutoSize));
        }

        _toolbar.Controls.AddRange(controls);
        _toolbar.Paint += (_, e) =>
        {
            // Línea fina que separa la barra de la página.
            using var line = new Pen(_theme.Strip);
            e.Graphics.DrawLine(line, 0, _toolbar.Height - 1, _toolbar.Width, _toolbar.Height - 1);
        };
    }

    private void PaintAddressBox(object? sender, PaintEventArgs e)
    {
        var height = _addressBox.Height - 2;
        if (height <= 0 || _addressBox.Width <= height) return;

        using var path = new GraphicsPath();
        path.AddArc(0, 0, height, height, 90, 180);
        path.AddArc(_addressBox.Width - height - 2, 0, height, height, 270, 180);
        path.CloseFigure();
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var fill = new SolidBrush(_theme.Field);
        e.Graphics.FillPath(fill, path);

        if (!_address.Focused) return;

        using var ring = new Pen(_theme.Logo, 1.5f);
        e.Graphics.DrawPath(ring, path);
    }

    // Número de bloqueos de la página sobre el icono del escudo.
    private void PaintBlockedCount(object? sender, PaintEventArgs e)
    {
        var count = _active?.Blocked ?? 0;
        if (count == 0) return;

        const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
            | TextFormatFlags.NoPadding;
        var text = count > 99 ? "99+" : count.ToString();
        var size = TextRenderer.MeasureText(text, _badgeFont, Size.Empty, TextFormatFlags.NoPadding);
        var bounds = new Rectangle(
            _shield.Width - size.Width - 5, _shield.Height - size.Height - 1, size.Width + 4, size.Height);
        using var fill = new SolidBrush(_theme.Logo);
        e.Graphics.FillRectangle(fill, bounds);
        TextRenderer.DrawText(e.Graphics, text, _badgeFont, bounds, _theme.Mark, flags);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _translateTimer.Dispose();
            _outsideTimer.Dispose();
            _memoryTimer.Dispose();
            _memoryMenu.Dispose();
            _menu.Dispose();
            _shieldMenu.Dispose();
            _translateMenu.Dispose();
            _toolTip.Dispose();
            _iconFont.Dispose();
            _smallIconFont.Dispose();
            _badgeFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
