using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

namespace LarpOptimized;

internal sealed class MainForm : Form
{
    // Glifos de la fuente de iconos incluida en Windows 10 y 11.
    private const string BackGlyph = "\uE72B";
    private const string ForwardGlyph = "\uE72A";
    private const string ReloadGlyph = "\uE72C";
    private const string StopGlyph = "\uE711";
    private const string StarGlyph = "\uE734";
    private const string StarFilledGlyph = "\uE735";
    private const string DownloadGlyph = "\uE896";
    private const string MenuGlyph = "\uE712";

    private readonly List<BrowserTab> _tabs = [];
    private readonly Stack<string> _closed = new();
    private readonly TabStrip _strip;
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Color.White };
    private TableLayoutPanel? _addressBox;
    private readonly TableLayoutPanel _toolbar = new();
    private readonly TextBox _address = new()
    {
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
        BorderStyle = BorderStyle.None,
        PlaceholderText = "Busca o escribe una dirección",
    };
    private readonly Font _iconFont = new("Segoe MDL2 Assets", 11f);
    private readonly Button _back;
    private readonly Button _forward;
    private readonly Button _reload;
    private readonly Button _star;
    private readonly Button _downloads;
    private readonly Button _menuButton;
    private readonly ContextMenuStrip _menu = new();
    private readonly ToolTip _toolTip = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 5000 };
    private readonly TimeSpan _suspendDelay;
    private readonly string _folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LarpOptimized");
    private DataStore? _store;
    private Theme _theme = Theme.All[0];
    private CoreWebView2Environment? _environment;
    private BrowserTab? _active;
    private FormWindowState _stateBeforeFullScreen;
    private bool _fullScreen;
    private bool _engineFailed;
    private bool _updating;
    private bool _themeIcon;

    public MainForm(TimeSpan suspendDelay)
    {
        _suspendDelay = suspendDelay;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.5f);
        Text = "LarpOptimized";
        ClientSize = new Size(1100, 700);
        StartPosition = FormStartPosition.CenterScreen;
        _strip = new TabStrip(_tabs);
        _back = CreateButton(BackGlyph, "Atrás (Alt+←)", () => Core?.GoBack());
        _forward = CreateButton(ForwardGlyph, "Adelante (Alt+→)", () => Core?.GoForward());
        _reload = CreateButton(ReloadGlyph, "Recargar (F5)", ReloadOrStop);
        _star = CreateButton(StarGlyph, "Guardar en favoritos (Ctrl+D)", ToggleFavorite);
        _downloads = CreateButton(DownloadGlyph, "Descargas (Ctrl+J)", ShowDownloads);
        _menuButton = CreateButton(MenuGlyph, "Menú", () => _menu.Show(_menuButton!, 0, _menuButton!.Height));

        // Caja redondeada alrededor de la barra de direcciones.
        var addressBox = _addressBox = new TableLayoutPanel
        {
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Height = 32,
            ColumnCount = 1,
            Padding = new Padding(12, 0, 12, 0),
        };
        addressBox.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        addressBox.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        addressBox.Controls.Add(_address);
        addressBox.Paint += PaintAddressBox;
        addressBox.Resize += (_, _) => addressBox.Invalidate();

        _toolbar.Dock = DockStyle.Top;
        _toolbar.Height = 44;
        _toolbar.Padding = new Padding(4, 4, 4, 4);
        _toolbar.ColumnCount = 7;
        _toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (var column = 0; column < 7; column++)
        {
            _toolbar.ColumnStyles.Add(column == 3
                ? new ColumnStyle(SizeType.Percent, 100)
                : new ColumnStyle(SizeType.AutoSize));
        }
        _toolbar.Controls.AddRange([_back, _forward, _reload, addressBox, _star, _downloads, _menuButton]);

        // El orden importa: el último añadido queda arriba del todo.
        Controls.Add(_content);
        Controls.Add(_toolbar);
        Controls.Add(_strip);
        ResumeLayout(false);
        PerformLayout();

        BuildMenu();
        var saved = LoadThemeName();
        ApplyTheme(Theme.All.FirstOrDefault(t => t.Name == saved) ?? Theme.All[0]);

        _strip.TabSelected += SelectTab;
        _strip.TabClosed += CloseTab;
        _strip.NewTabClicked += async () => await OpenBlankTabAsync();
        _address.KeyDown += OnAddressKeyDown;
        _timer.Tick += async (_, _) =>
        {
            _store?.SaveHistory();
            await SuspendIdleTabsAsync(_suspendDelay);
        };
        Shown += async (_, _) => await StartAsync();
        FormClosing += (_, _) => _store?.SaveHistory();
    }

    private CoreWebView2? Core => _active?.View.CoreWebView2;

    private Button CreateButton(string glyph, string help, Action click)
    {
        var button = new Button
        {
            Text = glyph,
            Font = _iconFont,
            Size = new Size(34, 32),
            Margin = new Padding(1),
            Anchor = AnchorStyles.None,
            FlatStyle = FlatStyle.Flat,
            TabStop = false,
        };
        button.FlatAppearance.BorderSize = 0;
        button.Click += (_, _) => click();
        _toolTip.SetToolTip(button, help);
        return button;
    }

    private void PaintAddressBox(object? sender, PaintEventArgs e)
    {
        var box = (Control)sender!;
        var height = box.Height - 1;
        using var path = new GraphicsPath();
        path.AddArc(0, 0, height, height, 90, 180);
        path.AddArc(box.Width - height - 1, 0, height, height, 270, 180);
        path.CloseFigure();
        using var fill = new SolidBrush(_theme.Field);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.FillPath(fill, path);
    }

    private void BuildMenu()
    {
        void Add(string text, string keys, Action action) =>
            _menu.Items.Add(new ToolStripMenuItem(text, null, (_, _) => action()) { ShortcutKeyDisplayString = keys });

        Add("Nueva pestaña", "Ctrl+T", async () => await OpenBlankTabAsync());
        Add("Reabrir pestaña cerrada", "Ctrl+Shift+T", async () => await ReopenTabAsync());
        _menu.Items.Add(new ToolStripSeparator());
        Add("Historial", "Ctrl+H", ShowHistory);
        Add("Favoritos", "Ctrl+Shift+O", ShowFavorites);
        Add("Descargas", "Ctrl+J", ShowDownloads);
        _menu.Items.Add(new ToolStripSeparator());
        var themes = new ToolStripMenuItem("Tema");
        foreach (var theme in Theme.All)
        {
            themes.DropDownItems.Add(new ToolStripMenuItem(theme.Name, null, (_, _) => ChooseTheme(theme)));
        }
        _menu.Items.Add(themes);
        Add("Pantalla completa", "F11", () => SetFullScreen(!_fullScreen));
        Add("Suspender las otras pestañas ahora", "", async () => await SuspendIdleTabsAsync(TimeSpan.Zero));
        Add("Borrar datos de navegación…", "", async () => await ClearDataAsync());
        _menu.Items.Add(new ToolStripSeparator());
        Add("Buscar actualizaciones", "", async () => await CheckForUpdatesAsync(silent: false));
    }

    private string ThemeFile => Path.Combine(_folder, "tema.txt");

    private string? LoadThemeName()
    {
        try
        {
            return File.Exists(ThemeFile) ? File.ReadAllText(ThemeFile).Trim() : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void ChooseTheme(Theme theme)
    {
        ApplyTheme(theme);
        try
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(ThemeFile, theme.Name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Si no se puede guardar, el tema dura hasta cerrar el navegador.
        }
    }

    private void ApplyTheme(Theme theme)
    {
        _theme = theme;
        var previous = Icon;
        Icon = theme.CreateIcon(); // El icono del .exe y del escritorio no cambia.
        if (_themeIcon) previous?.Dispose(); // Nunca se libera el icono por defecto de Windows.
        _themeIcon = true;
        BackColor = theme.Toolbar;
        _toolbar.BackColor = theme.Toolbar;
        _address.BackColor = theme.Field;
        _address.ForeColor = theme.Text;
        foreach (var button in _toolbar.Controls.OfType<Button>())
        {
            button.BackColor = theme.Toolbar;
            button.ForeColor = theme.Text;
            button.FlatAppearance.MouseOverBackColor = theme.Field;
        }

        _strip.SetTheme(theme);
        ThemeMenu(_menu, new ToolStripProfessionalRenderer(new MenuColors(theme)));
        _addressBox?.Invalidate(true);
        if (IsHandleCreated) theme.ApplyTitleBar(Handle);

        foreach (var tab in _tabs)
        {
            ApplyPageTheme(tab);
        }
    }

    private void ThemeMenu(ToolStripDropDown menu, ToolStripRenderer renderer)
    {
        menu.Renderer = renderer;
        menu.BackColor = _theme.Toolbar;
        foreach (var item in menu.Items.OfType<ToolStripMenuItem>())
        {
            item.ForeColor = _theme.Text;
            item.Checked = item.Text == _theme.Name;
            if (item.HasDropDownItems) ThemeMenu(item.DropDown, renderer);
        }
    }

    // Las webs con modo oscuro siguen al tema; la pestaña en blanco toma su color.
    private void ApplyPageTheme(BrowserTab tab)
    {
        var core = tab.View.CoreWebView2;
        var blank = core is null || core.Source == "about:blank";
        tab.View.DefaultBackgroundColor = blank ? _theme.Toolbar : Color.White;

        if (core is not null)
        {
            core.Profile.PreferredColorScheme = _theme.Dark
                ? CoreWebView2PreferredColorScheme.Dark
                : CoreWebView2PreferredColorScheme.Light;

            if (tab.IsHome && blank && !tab.IsSuspended)
            {
                _ = core.ExecuteScriptAsync($"document.documentElement.style.cssText='{HomePage.Variables(_theme)}'");
            }
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _theme.ApplyTitleBar(Handle);
    }

    private async Task StartAsync()
    {
        try
        {
            // La carpeta junto al .exe puede no permitir escritura, así que se usa AppData.
            _store = new DataStore(_folder);
            _environment = await CoreWebView2Environment.CreateAsync(
                userDataFolder: Path.Combine(_folder, "WebView2"));
        }
        catch (Exception ex)
        {
            var message = ex is WebView2RuntimeNotFoundException
                ? "Falta Microsoft Edge WebView2 Runtime. Instálalo desde:\nhttps://developer.microsoft.com/microsoft-edge/webview2/"
                : "No se pudo iniciar el navegador:\n" + ex.Message;
            MessageBox.Show(this, message, "LarpOptimized", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
            return;
        }

        _timer.Start();
        await OpenBlankTabAsync();

        // Se comprueba una sola vez, un poco después de arrancar para no retrasar el inicio.
        await Task.Delay(TimeSpan.FromSeconds(8));
        if (!IsDisposed) await CheckForUpdatesAsync(silent: true);
    }

    // silent: la comprobación automática no muestra nada si no hay versión nueva o falla.
    private async Task CheckForUpdatesAsync(bool silent)
    {
        if (_updating || Updater.CurrentBuild == 0) return;

        _updating = true;
        try
        {
            var update = await Updater.FindAsync();
            if (IsDisposed) return;

            if (update is null)
            {
                if (!silent) MessageBox.Show(this, "Ya tienes la última versión.", "LarpOptimized");
                return;
            }

            var answer = MessageBox.Show(this,
                $"Hay una versión nueva (prueba-{update.Build}). Se descargará, se instalará y el navegador "
                + "se reiniciará; las pestañas abiertas se cerrarán. ¿Actualizar ahora?",
                "LarpOptimized", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) return;

            silent = false;
            Text = "Descargando actualización… - LarpOptimized";
            var installer = await Updater.DownloadAsync(update);
            if (IsDisposed) return;

            Process.Start(new ProcessStartInfo(installer, "/SILENT /NORESTART /relaunch=1") { UseShellExecute = true });
            Close();
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException
            or InvalidDataException or System.Text.Json.JsonException or KeyNotFoundException
            or UnauthorizedAccessException or Win32Exception)
        {
            if (silent || IsDisposed) return;

            var reason = ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.NotFound }
                ? "Las descargas no son públicas todavía."
                : ex.Message;
            MessageBox.Show(this, "No se pudo actualizar.\n" + reason, "LarpOptimized");
            UpdateWindowTitle();
        }
        finally
        {
            _updating = false;
        }
    }

    private async Task OpenBlankTabAsync()
    {
        var tab = await OpenTabAsync();
        if (tab is null) return;

        tab.View.CoreWebView2.NavigateToString(
            HomePage.Build(_theme, _store?.Favorites ?? [], _store?.History ?? []));
        if (tab == _active) FocusAddressBar();
    }

    private async Task ReopenTabAsync()
    {
        if (!_closed.TryPop(out var url)) return;

        var tab = await OpenTabAsync();
        tab?.View.CoreWebView2.Navigate(url);
    }

    private async Task<BrowserTab?> OpenTabAsync()
    {
        if (_environment is null) return null;

        var tab = new BrowserTab();
        ApplyPageTheme(tab);
        tab.Changed += () => OnTabChanged(tab);
        _tabs.Add(tab);
        _content.Controls.Add(tab.View);
        SelectTab(tab);

        try
        {
            await tab.View.EnsureCoreWebView2Async(_environment);
        }
        catch (Exception ex)
        {
            if (tab.IsClosed) return null; // Se cerró mientras cargaba.

            MessageBox.Show(this, "No se pudo abrir la pestaña:\n" + ex.Message, "LarpOptimized");
            CloseTab(tab);
            return null;
        }

        if (tab.IsClosed) return null;

        Subscribe(tab, tab.View.CoreWebView2);
        if (tab == _active) UpdateToolbar();
        return tab;
    }

    private void Subscribe(BrowserTab tab, CoreWebView2 core)
    {
        // Contraseñas: las guarda cifradas el propio motor, previa confirmación del usuario.
        core.Settings.IsPasswordAutosaveEnabled = true;
        ApplyPageTheme(tab);

        core.DocumentTitleChanged += (_, _) =>
        {
            tab.SetTitle(core.DocumentTitle);
            if (IsWeb(core.Source)) _store?.SetTitle(core.Source, core.DocumentTitle);
        };
        core.SourceChanged += (_, _) =>
        {
            ApplyPageTheme(tab);
            if (IsWeb(core.Source)) _store?.AddVisit(core.Source, core.DocumentTitle);
            if (tab == _active) UpdateToolbar();
        };
        core.HistoryChanged += (_, _) => { if (tab == _active) UpdateToolbar(); };
        core.NavigationStarting += (_, e) =>
        {
            if (e.Uri.StartsWith(HomePage.SearchPrefix, StringComparison.Ordinal))
            {
                e.Cancel = true;
                var url = SearchTarget(e.Uri[HomePage.SearchPrefix.Length..]);
                BeginInvoke(() => { if (!tab.IsClosed) core.Navigate(url); });
                return;
            }

            // NavigateToString llega como "data:"; solo la página de inicio se carga así desde el programa.
            tab.IsHome = e.Uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase);
            tab.IsLoading = true;
            if (tab == _active) UpdateToolbar();
        };
        core.NavigationCompleted += (_, _) =>
        {
            tab.IsLoading = false;
            if (tab == _active) UpdateToolbar();
        };
        core.FaviconChanged += async (_, _) => await LoadIconAsync(tab, core);
        core.ContainsFullScreenElementChanged += (_, _) =>
        {
            if (tab == _active) SetFullScreen(core.ContainsFullScreenElement);
        };
        core.WindowCloseRequested += (_, _) => BeginInvoke(() => CloseTab(tab));
        core.NewWindowRequested += OnNewWindowRequested;
        core.ProcessFailed += (_, e) =>
        {
            var kind = e.ProcessFailedKind;
            BeginInvoke(() => OnProcessFailed(tab, kind));
        };
        tab.View.KeyDown += (_, e) => e.Handled = HandleShortcut(e.KeyData);
    }

    // Lo escrito en el buscador de inicio; desde ahí solo se abren direcciones web.
    private static string SearchTarget(string query)
    {
        var text = Uri.UnescapeDataString(query.Replace('+', ' '));
        var url = AddressParser.ToUrl(text);
        return IsWeb(url) ? url : "https://duckduckgo.com/?q=" + Uri.EscapeDataString(text);
    }

    private static bool IsWeb(string url) =>
        url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

    private static async Task LoadIconAsync(BrowserTab tab, CoreWebView2 core)
    {
        try
        {
            using var stream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
            if (tab.IsClosed) return;

            using var image = Image.FromStream(stream);
            tab.SetIcon(new Bitmap(image));
        }
        catch (Exception ex) when (ex is ArgumentException or COMException or InvalidOperationException)
        {
            if (!tab.IsClosed) tab.SetIcon(null); // La página no tiene icono.
        }
    }

    // Los enlaces y ventanas emergentes se abren como pestañas.
    private async void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        if (!e.IsUserInitiated) return; // Bloquea ventanas que la página abre sola.

        using var deferral = e.GetDeferral();
        await Task.Yield(); // Sale del evento antes de crear otra vista.

        var tab = await OpenTabAsync();
        if (tab is not null) e.NewWindow = tab.View.CoreWebView2;
    }

    private void OnProcessFailed(BrowserTab tab, CoreWebView2ProcessFailedKind kind)
    {
        if (kind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
        {
            if (_engineFailed) return;

            _engineFailed = true;
            _timer.Stop();
            _store?.SaveHistory();
            MessageBox.Show(this, "El motor del navegador se cerró. LarpOptimized se va a reiniciar.", "LarpOptimized");
            Application.Restart();
        }
        else if (kind == CoreWebView2ProcessFailedKind.RenderProcessExited && !tab.IsClosed)
        {
            tab.SetTitle("La página falló, recárgala");
        }
    }

    private void SelectTab(BrowserTab tab)
    {
        if (_active != tab) SetFullScreen(false);

        _active = tab;
        foreach (var other in _tabs)
        {
            if (other != tab) other.Deactivate();
        }

        tab.Activate();
        _strip.Invalidate();
        UpdateToolbar();
    }

    private void OnTabChanged(BrowserTab tab)
    {
        _strip.Invalidate();
        if (tab == _active) UpdateWindowTitle();
    }

    private void CloseTab(BrowserTab tab)
    {
        var index = _tabs.IndexOf(tab);
        if (index < 0) return;

        if (_tabs.Count == 1)
        {
            Close();
            return;
        }

        if (tab.View.CoreWebView2?.Source is { } url && IsWeb(url)) _closed.Push(url);
        if (tab == _active) SelectTab(_tabs[index == 0 ? 1 : index - 1]);

        _tabs.Remove(tab);
        _content.Controls.Remove(tab.View);
        tab.Dispose();
        _strip.Invalidate();
    }

    private void CycleTab(int step)
    {
        if (_active is null) return;

        SelectTab(_tabs[(_tabs.IndexOf(_active) + step + _tabs.Count) % _tabs.Count]);
    }

    private void UpdateWindowTitle() =>
        Text = _active is null ? "LarpOptimized" : _active.Title + " - LarpOptimized";

    private void UpdateToolbar()
    {
        var core = Core;
        var url = core is null || core.Source == "about:blank" ? "" : core.Source;
        var favorite = _store?.IsFavorite(url) == true;

        _back.Enabled = core?.CanGoBack == true;
        _forward.Enabled = core?.CanGoForward == true;
        _reload.Enabled = core is not null;
        _reload.Text = _active?.IsLoading == true ? StopGlyph : ReloadGlyph;
        _downloads.Enabled = core is not null;
        _star.Enabled = url.Length > 0;
        _star.Text = favorite ? StarFilledGlyph : StarGlyph;
        _address.Text = url;
        UpdateWindowTitle();
    }

    private void ReloadOrStop()
    {
        if (_active?.IsLoading == true) Core?.Stop();
        else Core?.Reload();
    }

    private void ToggleFavorite()
    {
        if (Core is not { } core || core.Source == "about:blank") return;

        _store?.ToggleFavorite(core.Source, core.DocumentTitle);
        UpdateToolbar();
    }

    private void ShowDownloads() => Core?.OpenDefaultDownloadDialog();

    private void ShowHistory()
    {
        if (_store is { } store) ShowList("Historial", store.History, store.RemoveVisit);
    }

    private void ShowFavorites()
    {
        if (_store is { } store)
        {
            ShowList("Favoritos", store.Favorites, url => store.ToggleFavorite(url, ""));
        }
    }

    private void ShowList(string title, IReadOnlyList<Entry> entries, Action<string> remove)
    {
        using var dialog = new ListDialog(title, entries, remove, _theme) { Icon = Icon };
        var accepted = dialog.ShowDialog(this) == DialogResult.OK;
        UpdateToolbar();

        if (accepted && dialog.SelectedUrl is { } url) Navigate(url);
    }

    private async Task ClearDataAsync()
    {
        if (Core is not { } core) return;

        var answer = MessageBox.Show(this,
            "Se borrarán el historial, cookies, caché y contraseñas guardadas. Los favoritos se conservan. ¿Continuar?",
            "LarpOptimized", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;

        await core.Profile.ClearBrowsingDataAsync();
        _closed.Clear();
        _store?.ClearHistory();
    }

    private void SetFullScreen(bool on)
    {
        if (on == _fullScreen) return;

        _fullScreen = on;
        _strip.Visible = !on;
        _toolbar.Visible = !on;

        if (on)
        {
            _stateBeforeFullScreen = WindowState;
            WindowState = FormWindowState.Normal; // Necesario para que tape la barra de tareas.
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
        }
        else
        {
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.Sizable;
            WindowState = _stateBeforeFullScreen;
        }
    }

    private async Task SuspendIdleTabsAsync(TimeSpan delay)
    {
        foreach (var tab in _tabs.ToList())
        {
            if (tab.IsClosed) continue;

            try
            {
                await tab.SuspendIfIdleAsync(delay);
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException)
            {
                // La pestaña se cerró o falló en este momento; se reintenta en el siguiente ciclo.
            }
        }
    }

    private void Navigate(string url)
    {
        if (Core is not { } core) return;

        try
        {
            core.Navigate(url);
            _active?.View.Focus();
        }
        catch (ArgumentException)
        {
            MessageBox.Show(this, "Esa dirección no es válida.", "LarpOptimized");
        }
    }

    private void OnAddressKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            e.SuppressKeyPress = true;
            UpdateToolbar();
            _address.SelectAll();
        }
        else if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            if (!string.IsNullOrWhiteSpace(_address.Text)) Navigate(AddressParser.ToUrl(_address.Text));
        }
    }

    private void FocusAddressBar()
    {
        _address.Focus();
        _address.SelectAll();
    }

    private bool HandleShortcut(Keys keys)
    {
        Action? action = keys switch
        {
            Keys.Control | Keys.T => async () => await OpenBlankTabAsync(),
            Keys.Control | Keys.Shift | Keys.T => async () => await ReopenTabAsync(),
            Keys.Control | Keys.W => () => { if (_active is { } tab) CloseTab(tab); },
            Keys.Control | Keys.Tab => () => CycleTab(1),
            Keys.Control | Keys.Shift | Keys.Tab => () => CycleTab(-1),
            Keys.Control | Keys.L => FocusAddressBar,
            Keys.Control | Keys.D => ToggleFavorite,
            Keys.Control | Keys.H => ShowHistory,
            Keys.Control | Keys.Shift | Keys.O => ShowFavorites,
            Keys.Control | Keys.J => ShowDownloads,
            Keys.F11 => () => SetFullScreen(!_fullScreen),
            _ => null,
        };
        if (action is null) return false;

        BeginInvoke(action); // Evita cerrar una vista desde dentro de su propio evento.
        return true;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        HandleShortcut(keyData) || base.ProcessCmdKey(ref msg, keyData);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _menu.Dispose();
            _toolTip.Dispose();
            _iconFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
