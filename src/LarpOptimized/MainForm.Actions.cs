using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace LarpOptimized;

// Menús, atajos y acciones del usuario.
internal sealed partial class MainForm
{
    private readonly ContextMenuStrip _menu = new();
    private readonly ContextMenuStrip _shieldMenu = new();
    private readonly ContextMenuStrip _translateMenu = new();
    private readonly ContextMenuStrip _tabMenu = new();
    private ToolStripMenuItem? _showOriginal;
    private ToolStripMenuItem? _translateNote;
    private ToolStripMenuItem? _restoreItem;
    private ToolStripMenuItem? _saverItem;
    private ToolStripRenderer? _menuRenderer;

    private static ToolStripMenuItem AddItem(
        ToolStripItemCollection items, string text, string keys, Action action, Func<bool>? isChecked = null)
    {
        var item = new ToolStripMenuItem(text, null, (_, _) => action())
        {
            ShortcutKeyDisplayString = keys,
            Tag = isChecked,
        };
        items.Add(item);
        return item;
    }

    private static ToolStripMenuItem AddSubmenu(ToolStripItemCollection items, string text)
    {
        var item = new ToolStripMenuItem(text);
        items.Add(item);
        return item;
    }

    private void BuildMenus()
    {
        _menu.Closed += ReturnToPage;
        _shieldMenu.Closed += ReturnToPage;
        _translateMenu.Closed += ReturnToPage;
        _tabMenu.Closed += ReturnToPage;

        var items = _menu.Items;
        AddItem(items, "Nueva pestaña", "Ctrl+T", () => Run(OpenBlankTabAsync));
        AddItem(items, "Reabrir pestaña cerrada", "Ctrl+Shift+T", () => Run(ReopenTabAsync));
        AddItem(items, "Buscar pestañas", "Ctrl+Shift+A", ShowTabList);
        _restoreItem = AddItem(items, "Restaurar la sesión anterior", "", RestoreSession);
        items.Add(new ToolStripSeparator());
        AddItem(items, "Historial", "Ctrl+H", ShowHistory);
        AddItem(items, "Favoritos", "Ctrl+Shift+O", ShowFavorites);
        AddItem(items, "Descargas", "Ctrl+J", ShowDownloads);
        AddItem(items, "Contraseñas", "", ShowPasswords);
        items.Add(new ToolStripSeparator());

        var zoom = AddSubmenu(items, "Zoom").DropDownItems;
        AddItem(zoom, "Acercar", "Ctrl++", () => Zoom(0.1));
        AddItem(zoom, "Alejar", "Ctrl+-", () => Zoom(-0.1));
        AddItem(zoom, "Restablecer", "Ctrl+0", () => Zoom(0));
        AddItem(items, "Imprimir…", "Ctrl+P", () => Core?.ShowPrintUI());
        AddItem(items, "Pantalla completa", "F11", () => SetFullScreen(!_fullScreen));
        items.Add(new ToolStripSeparator());

        var settings = AddSubmenu(items, "Ajustes").DropDownItems;
        AddThemes(AddSubmenu(settings, "Tema").DropDownItems);

        var engines = AddSubmenu(settings, "Buscador").DropDownItems;
        foreach (var engine in AddressParser.Engines.Keys)
        {
            AddItem(engines, engine, "", () => ChooseEngine(engine), () => _settings.SearchEngine == engine);
        }

        var video = AddSubmenu(settings, "Aceleración de video").DropDownItems;
        foreach (var mode in Settings.VideoModes.Keys)
        {
            AddItem(video, mode, "", () => ChooseVideoMode(mode), () => _settings.VideoMode == mode);
        }

        _saverItem = AddItem(settings, SaverText, "", ToggleBatterySaver, () => SaverOn);
        AddItem(settings, "Recuperar las pestañas al abrir", "", ToggleRestoreOnStart, () => _settings.RestoreOnStart);
        AddItem(settings, "Ofrecer guardar contraseñas", "", ToggleSavePasswords, () => _settings.SavePasswords);
        AddItem(settings, "Suspender las otras pestañas ahora", "", () => Run(() => SuspendIdleTabsAsync(TimeSpan.Zero)));
        AddItem(settings, "Usar como navegador predeterminado…", "", ChooseAsDefaultBrowser);
        AddHomeItems(AddSubmenu(settings, "Página de inicio").DropDownItems);
        AddHomeItems(_homeMenu.Items);
        AddThemes(AddSubmenu(_homeMenu.Items, "Tema").DropDownItems);
        _homeMenu.Closed += ReturnToPage;
        settings.Add(new ToolStripSeparator());
        AddItem(settings, "Borrar datos de navegación…", "Ctrl+Shift+Supr", () => Run(ClearDataAsync));

        items.Add(new ToolStripSeparator());
        AddItem(items, "Buscar actualizaciones", "", () => Run(() => CheckForUpdatesAsync(silent: false)));
        AddItem(items, "Acerca de LarpOptimized", "", ShowAbout);

        foreach (var (code, name) in Translator.Languages)
        {
            AddItem(_translateMenu.Items, "Traducir al " + name.ToLowerInvariant(), "", () => Translate(code),
                () => _active?.Translation?.Language == code);
        }

        _translateMenu.Items.Add(new ToolStripSeparator());
        _showOriginal = AddItem(_translateMenu.Items, "Ver original", "", ShowOriginal);
        _translateNote = new ToolStripMenuItem("El texto de la página se envía a Google");
        _translateMenu.Items.Add(_translateNote);

        _translateTimer.Tick += (_, _) => OnTranslateTimer();
        WatchMenus();
    }

    private static void RefreshChecks(ToolStripItemCollection items)
    {
        foreach (var item in items.OfType<ToolStripMenuItem>())
        {
            if (item.Tag is Func<bool> isChecked) item.Checked = isChecked();
            RefreshChecks(item.DropDownItems);
        }
    }

    private void CloseMenus()
    {
        _menu.Close();
        _shieldMenu.Close();
        _translateMenu.Close();
        _tabMenu.Close();
        _keyMenu.Close();
        _homeMenu.Close();
        _memoryMenu.Close();
        _suggestions.Hide();
    }

    private void ShowTabMenu(BrowserTab tab, Point location)
    {
        while (_tabMenu.Items.Count > 0) _tabMenu.Items[0].Dispose();

        var items = _tabMenu.Items;
        AddItem(items, "Cerrar pestaña", "Ctrl+W", () => CloseTab(tab));
        AddItem(items, "Cerrar las demás pestañas", "", () => CloseOtherTabs(tab)).Enabled = _tabs.Count > 1;
        if (tab.IsPlayingAudio || tab.IsMuted)
        {
            items.Add(new ToolStripSeparator());
            AddItem(items, tab.IsMuted ? "Activar sonido" : "Silenciar", "", tab.ToggleMute);
        }

        if (_menuRenderer is not null) ThemeMenu(_tabMenu, _menuRenderer);
        _menuButton.Focus(); // Igual que en ShowUnder: el teclado tiene que llegar al menú.
        _menuOwner = null;
        _tabMenu.Show(_strip, location);
    }

    private void ShowTabList()
    {
        var tabs = _tabs.ToList();

        // La "fecha" es la posición: distingue pestañas iguales. La ventana lista del final al principio.
        var entries = tabs
            .Select((tab, i) => new Entry(IsWeb(tab.Url) ? tab.Url : "", tab.Title, new DateTime(i)))
            .Reverse()
            .ToList();

        void CloseEntry(Entry entry)
        {
            if (_tabs.Count == 1) return;

            CloseTab(tabs[(int)entry.Date.Ticks]);
            entries.Remove(entry);
        }

        using var dialog = new ListDialog("Pestañas abiertas", entries, CloseEntry, _theme, "cierra") { Icon = Icon };
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Selected is not { } chosen) return;

        SelectTab(tabs[(int)chosen.Date.Ticks]);
        _active?.View.Focus();
    }

    // Al salir de un menú con Esc, el teclado vuelve a la página.
    private void ReturnToPage(object? sender, ToolStripDropDownClosedEventArgs e)
    {
        if (e.CloseReason == ToolStripDropDownCloseReason.Keyboard) _active?.View.Focus();
    }

    private void ShowMenu()
    {
        RefreshChecks(_menu.Items);
        if (_saverItem is not null) _saverItem.Text = SaverText;
        if (_restoreItem is not null) _restoreItem.Enabled = _previous is not null;
        ShowUnder(_menu, _menuButton);
    }

    private void ShowTranslateMenu()
    {
        var url = Core?.Source ?? "";
        foreach (ToolStripItem item in _translateMenu.Items) item.Enabled = IsWeb(url);
        if (_showOriginal is not null)
        {
            _showOriginal.Enabled = _active?.Translation is not null || Translator.IsTranslated(url);
        }

        if (_translateNote is not null) _translateNote.Enabled = false;
        RefreshChecks(_translateMenu.Items);
        ShowUnder(_translateMenu, _translate);
    }

    // Se reconstruye cada vez porque depende de la página que se está viendo.
    private void ShowShieldMenu()
    {
        while (_shieldMenu.Items.Count > 0) _shieldMenu.Items[0].Dispose();

        var items = _shieldMenu.Items;
        items.Add(new ToolStripMenuItem($"Bloqueados en esta página: {_active?.Blocked ?? 0}") { Enabled = false });
        items.Add(new ToolStripMenuItem($"Bloqueados en total: {_settings.BlockedTotal:N0}") { Enabled = false });
        items.Add(new ToolStripSeparator());
        AddItem(items, "Bloquear anuncios y rastreadores", "", ToggleAdBlock, () => _settings.BlockAds);

        var site = AdBlocker.Site(_active?.PageHost ?? "");
        if (_settings.BlockAds && site.Length > 0 && _active?.IsHome != true)
        {
            // Marcado significa "bloqueando": es lo normal; desmarcarlo crea una excepción.
            AddItem(items, "Bloquear en este sitio (" + site + ")", "", () => ToggleAllowedSite(site),
                () => !_settings.AllowedSites.Contains(site));
        }

        if (_menuRenderer is not null) ThemeMenu(_shieldMenu, _menuRenderer);
        RefreshChecks(items);
        ShowUnder(_shieldMenu, _shield);
    }

    private void SaveSettings()
    {
        _settings.Save(_folder);
        _settingsChanged = false;
    }

    private void ToggleAdBlock()
    {
        _settings.BlockAds = !_settings.BlockAds;
        SaveSettings();
        foreach (var tab in _tabs)
        {
            if (tab.View.CoreWebView2 is { } core) ApplyProtection(core);
        }

        Run(ReprotectAsync);
    }

    private void ToggleAllowedSite(string site)
    {
        if (!_settings.AllowedSites.Remove(site)) _settings.AllowedSites.Add(site);
        SaveSettings();
        Run(ReprotectAsync);
    }

    // En equipos de 4 GB o menos (con margen: Windows ve algo menos) se activa solo.
    private bool LowMemory => _memoryMb is > 0 and <= 4608;

    private bool SaverOn => _settings.SaverChoice ?? (_settings.BatterySaver || LowMemory);

    private string SaverText => _settings.SaverChoice is null && LowMemory
        ? "Modo ahorro (automático: poca RAM)"
        : "Modo ahorro (suspender tras 1 minuto)";

    private void ToggleBatterySaver()
    {
        _settings.SaverChoice = !SaverOn;
        SaveSettings();
    }

    private void ToggleRestoreOnStart()
    {
        _settings.RestoreOnStart = !_settings.RestoreOnStart;
        SaveSettings();
    }

    private void ChooseEngine(string engine)
    {
        _settings.SearchEngine = engine;
        SaveSettings();
        RefreshHome();
    }

    private void ChooseVideoMode(string mode)
    {
        if (_settings.VideoMode == mode) return;

        _settings.VideoMode = mode;
        SaveSettings();
        MessageBox.Show(this, "Se aplicará cuando cierres el navegador y lo vuelvas a abrir.", "LarpOptimized");
    }

    private void AddThemes(ToolStripItemCollection items)
    {
        foreach (var theme in Theme.All)
        {
            AddItem(items, theme.Name, "", () => ChooseTheme(theme.Name), () => _theme.Name == theme.Name);
        }

        items.Add(new ToolStripSeparator());
        AddItem(items, Theme.OwnLight + "…", "", () => ChooseColor(Theme.OwnLight), () => _theme.Name == Theme.OwnLight);
        AddItem(items, Theme.OwnDark + "…", "", () => ChooseColor(Theme.OwnDark), () => _theme.Name == Theme.OwnDark);
        AddItem(items, Theme.FromBackground, "", () => ChooseTheme(Theme.FromBackground),
            () => _theme.Name == Theme.FromBackground);
    }

    private void ChooseColor(string name)
    {
        using var dialog = new ColorDialog { Color = Color.FromArgb(255, Color.FromArgb(_settings.CustomColor)), FullOpen = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        _settings.CustomColor = dialog.Color.ToArgb();
        ChooseTheme(name);
    }

    private void ChooseTheme(string name)
    {
        if (name == Theme.FromBackground && Backgrounds.Accent(_settings.Background, _folder) is null)
        {
            MessageBox.Show(this, "Primero elige un fondo para la página de inicio (Personalizar → Fondo).",
                "LarpOptimized");
            return;
        }

        _settings.Theme = name;
        SaveSettings();
        ApplyTheme(CurrentTheme());
        RefreshHome();
    }

    // El tema guardado; los que salen de un color se generan aquí.
    private Theme CurrentTheme()
    {
        var own = Color.FromArgb(255, Color.FromArgb(_settings.CustomColor));
        return _settings.Theme switch
        {
            Theme.OwnLight => Theme.FromColor(Theme.OwnLight, own, dark: false),
            Theme.OwnDark => Theme.FromColor(Theme.OwnDark, own, dark: true),
            Theme.FromBackground when Backgrounds.Accent(_settings.Background, _folder) is { } accent =>
                Theme.FromColor(Theme.FromBackground, accent.Color, accent.Dark),
            var name => Theme.Find(name),
        };
    }

    private void ApplyTheme(Theme theme)
    {
        _theme = theme;
        var previous = Icon;
        Icon = theme.CreateIcon(); // El icono del .exe y del escritorio no cambia.
        if (_themeIcon) previous?.Dispose(); // Nunca se libera el icono por defecto de Windows.
        _themeIcon = true;

        BackColor = _content.BackColor = _toolbar.BackColor = theme.Toolbar;
        _address.BackColor = _security.BackColor = theme.Field;
        _address.ForeColor = theme.Text;
        foreach (var button in new[] { _back, _forward, _reload, _home, _shield, _translate, _downloads, _menuButton })
        {
            button.BackColor = theme.Toolbar;
            button.ForeColor = theme.Text;
            button.FlatAppearance.MouseOverBackColor = theme.Field;
        }

        _key.BackColor = _star.BackColor = theme.Field;
        _key.ForeColor = theme.Text;
        _key.FlatAppearance.MouseOverBackColor = _star.FlatAppearance.MouseOverBackColor = theme.Hover;
        ThemePasswordBar();

        _strip.SetTheme(theme);
        _menuRenderer = new ToolStripProfessionalRenderer(new MenuColors(theme));
        ThemeMenu(_menu, _menuRenderer);
        ThemeMenu(_translateMenu, _menuRenderer);
        ThemeMenu(_homeMenu, _menuRenderer);
        _addressBox.Invalidate(true);
        _toolbar.Invalidate();
        if (IsHandleCreated) theme.ApplyTitleBar(Handle);

        foreach (var tab in _tabs)
        {
            ApplyPageTheme(tab);
        }

        UpdateToolbar();
    }

    private void ThemeMenu(ToolStripDropDown menu, ToolStripRenderer renderer)
    {
        menu.Renderer = renderer;
        menu.BackColor = _theme.Toolbar;
        foreach (var item in menu.Items.OfType<ToolStripMenuItem>())
        {
            item.ForeColor = _theme.Text;
            if (item.HasDropDownItems) ThemeMenu(item.DropDown, renderer);
        }
    }

    // Las webs con modo oscuro siguen al tema; la pestaña en blanco toma su color.
    private void ApplyPageTheme(BrowserTab tab)
    {
        var core = tab.View.CoreWebView2;
        var blank = core is null || IsHomeAddress(core.Source);
        tab.View.DefaultBackgroundColor = blank ? _theme.Toolbar : Color.White;
        if (core is null) return;

        core.Profile.PreferredColorScheme = _theme.Dark
            ? CoreWebView2PreferredColorScheme.Dark
            : CoreWebView2PreferredColorScheme.Light;

        if (tab.IsHome && blank && !tab.IsSuspended)
        {
            _ = core.ExecuteScriptAsync($"document.documentElement.style.cssText='{HomePage.Variables(_theme)}'");
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _theme.ApplyTitleBar(Handle);
    }

    // Otra copia del programa pide que se muestre esta.
    private void BringToUser()
    {
        if (WindowState == FormWindowState.Minimized) ShowWindow(Handle, 9 /* restaurar */);
        Activate();
    }

    // Windows no deja que un programa se ponga solo como predeterminado: lo elige el usuario.
    private void ChooseAsDefaultBrowser()
    {
        using var registered = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications");
        if (registered?.GetValue("LarpOptimized") is null)
        {
            MessageBox.Show(this, "Instala el navegador con LarpOptimized-Setup.exe para poder elegirlo como predeterminado.",
                "LarpOptimized");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:defaultapps?registeredAppUser=LarpOptimized")
            {
                UseShellExecute = true,
            });
        }
        catch (Win32Exception ex)
        {
            Errors.Log(ex);
            MessageBox.Show(this, "Abre Configuración → Aplicaciones → Aplicaciones predeterminadas y elige LarpOptimized.",
                "LarpOptimized");
        }
    }

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);

    private void UpdateWindowTitle() =>
        Text = _active is null ? "LarpOptimized" : _active.Title + " - LarpOptimized";

    private void UpdateToolbar()
    {
        var core = Core;
        var url = core is null || IsHomeAddress(core.Source) ? "" : core.Source;
        var favorite = _store?.IsFavorite(url) == true;

        _back.Enabled = core?.CanGoBack == true;
        _forward.Enabled = core?.CanGoForward == true;
        _reload.Enabled = _home.Enabled = _downloads.Enabled = core is not null;
        _reload.Text = _active?.IsLoading == true ? StopGlyph : ReloadGlyph;
        _star.Enabled = url.Length > 0;
        _star.Text = favorite ? StarFilledGlyph : StarGlyph;
        _star.ForeColor = favorite ? _theme.Logo : _theme.Text;
        _translate.ForeColor =
            _active?.Translation is not null || Translator.IsTranslated(url) ? _theme.Logo : _theme.Text;
        _shield.Invalidate();
        UpdateSecurity(url);
        _key.Visible = PasswordVault.SiteOf(url) is { } site && Vault.For(site).Count > 0;
        UpdatePasswordBar();

        // No se pisa lo que se está escribiendo mientras la página carga.
        if (!(_address.Focused && _address.Modified)) _address.Text = url;
        UpdateWindowTitle();
    }

    private void UpdateSecurity(string url)
    {
        var (glyph, color, help) = url switch
        {
            "" => (SearchGlyph, _theme.Muted, "Busca o escribe una dirección"),
            _ when _active is { BadCertificate: true } =>
                (WarningGlyph, Color.FromArgb(217, 48, 37), "El certificado de este sitio no es válido: no escribas datos"),
            _ when url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) =>
                (LockGlyph, _theme.Muted, "Conexión cifrada"),
            _ when url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) =>
                (WarningGlyph, Color.FromArgb(234, 134, 0), "Conexión no segura: no escribas contraseñas"),
            _ => (PageGlyph, _theme.Muted, "Archivo de este equipo"),
        };
        _security.Text = glyph;
        _security.ForeColor = color;
        _security.AccessibleName = help;
        _toolTip.SetToolTip(_security, help);
    }

    private void ReloadOrStop()
    {
        if (_active?.IsLoading == true) Core?.Stop();
        else Core?.Reload();
    }

    private void Zoom(double step)
    {
        if (_active is not { } tab) return;

        tab.View.ZoomFactor = step == 0 ? 1 : Math.Clamp(tab.View.ZoomFactor + step, 0.3, 3);
    }

    private void ToggleFavorite()
    {
        if (Core is not { } core || IsHomeAddress(core.Source)) return;

        _store?.ToggleFavorite(core.Source, core.DocumentTitle);
        UpdateToolbar();
    }

    private void ShowDownloads() => Core?.OpenDefaultDownloadDialog();

    private void ShowHistory()
    {
        if (_store is { } store) ShowList("Historial", store.History, entry => store.RemoveVisit(entry.Url));
    }

    private void ShowFavorites()
    {
        if (_store is { } store)
        {
            ShowList("Favoritos", store.Favorites, entry => store.ToggleFavorite(entry.Url, ""));
        }
    }

    private void ShowList(string title, IReadOnlyList<Entry> entries, Action<Entry> remove)
    {
        using var dialog = new ListDialog(title, entries, remove, _theme) { Icon = Icon };
        var accepted = dialog.ShowDialog(this) == DialogResult.OK;
        TrimIcons();
        UpdateToolbar();

        if (accepted && dialog.Selected is { } entry) Navigate(entry.Url);
        else RefreshHome();
    }

    private void ShowAbout() =>
        MessageBox.Show(this,
            $"LarpOptimized {typeof(MainForm).Assembly.GetName().Version?.ToString(3)}\n"
            + $"Motor: WebView2 {_environment?.BrowserVersionString}\n"
            + $"Memoria del equipo: {_memoryMb / 1024.0:0.#} GB\n\n"
            + "Navegador ligero para Windows 10 y 11.",
            "Acerca de LarpOptimized");

    private async Task ClearDataAsync()
    {
        if (Core is not { } core) return;

        bool Confirm(string question) => MessageBox.Show(this, question, "LarpOptimized",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        if (!Confirm("Se borrarán el historial, las cookies y la caché. Los favoritos se conservan. ¿Continuar?")) return;

        var kinds = CoreWebView2BrowsingDataKinds.AllSite | CoreWebView2BrowsingDataKinds.DiskCache
            | CoreWebView2BrowsingDataKinds.BrowsingHistory | CoreWebView2BrowsingDataKinds.DownloadHistory
            | CoreWebView2BrowsingDataKinds.GeneralAutofill;
        var hasPasswords = !Vault.Available || Vault.All.Count > 0 || Vault.NeverSites.Count > 0;
        if (hasPasswords && Confirm("¿Borrar también las contraseñas guardadas?"))
        {
            kinds |= CoreWebView2BrowsingDataKinds.PasswordAutosave;
            Vault.Clear();
            foreach (var tab in _tabs) tab.Offer = null;
            UpdateToolbar();
        }

        await core.Profile.ClearBrowsingDataAsync(kinds);
        _store?.DeleteSession(); // La lista de pestañas guardadas también es historial.
        _previous = null;
        _closed.Clear();
        _store?.ClearHistory();
        TrimIcons(); // Quedan solo los logos de los favoritos.
        RefreshHome();
    }

    private void SetFullScreen(bool on)
    {
        if (on == _fullScreen) return;

        _fullScreen = on;
        _strip.Visible = !on;
        _toolbar.Visible = !on;
        UpdatePasswordBar();

        if (on)
        {
            _stateBeforeFullScreen = WindowState;
            _boundsBeforeFullScreen = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            WindowState = FormWindowState.Normal; // Necesario para que tape la barra de tareas.
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
        }
        else
        {
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.Sizable;
            Bounds = _boundsBeforeFullScreen;
            WindowState = _stateBeforeFullScreen;
        }
    }

    private void Navigate(string url)
    {
        if (_active is { } tab) TryNavigate(tab, url);
    }

    private void TryNavigate(BrowserTab tab, string url)
    {
        if (tab.View.CoreWebView2 is not { } core)
        {
            tab.PendingUrl = url; // La pestaña aún está arrancando.
            return;
        }

        try
        {
            core.Navigate(url);
            if (tab == _active) tab.View.Focus();
        }
        catch (ArgumentException)
        {
            MessageBox.Show(this, "Esa dirección no es válida.", "LarpOptimized");
        }
    }

    private void OnAddressKeyDown(object? sender, KeyEventArgs e)
    {
        if (_suggestions.Visible && e.KeyCode is Keys.Down or Keys.Up)
        {
            e.SuppressKeyPress = true;
            _suggestions.Step(e.KeyCode == Keys.Down ? 1 : -1);
        }
        else if (e.KeyCode == Keys.Escape)
        {
            e.SuppressKeyPress = true;
            if (_suggestions.Visible) // El primer Esc solo cierra la lista.
            {
                _suggestions.Hide();
                return;
            }

            _address.Modified = false;
            UpdateToolbar();
            _address.SelectAll();
        }
        else if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            if (_suggestions.Selected is { } chosen)
            {
                OpenSuggestion(chosen);
                return;
            }

            _suggestions.Hide();
            var text = _address.Text;
            if (string.IsNullOrWhiteSpace(text)) return;

            _address.Modified = false;
            Navigate(AddressParser.ToUrl(text, _settings.SearchEngine));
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
            Keys.Control | Keys.T => () => Run(OpenBlankTabAsync),
            Keys.Control | Keys.Shift | Keys.T => () => Run(ReopenTabAsync),
            Keys.Control | Keys.W => () => { if (_active is { } tab) CloseTab(tab); },
            Keys.Control | Keys.Tab => () => CycleTab(1),
            Keys.Control | Keys.Shift | Keys.Tab => () => CycleTab(-1),
            Keys.Control | Keys.L => FocusAddressBar,
            Keys.Control | Keys.D => ToggleFavorite,
            Keys.Control | Keys.H => ShowHistory,
            Keys.Control | Keys.Shift | Keys.A => ShowTabList,
            Keys.Control | Keys.Shift | Keys.O => ShowFavorites,
            Keys.Control | Keys.J => ShowDownloads,
            Keys.Control | Keys.Shift | Keys.Delete => () => Run(ClearDataAsync),
            Keys.Alt | Keys.F => ShowMenu,
            Keys.Alt | Keys.Home => GoHome,
            // También fuera de la página (p. ej. tras usar un menú), no solo dentro de ella.
            Keys.Alt | Keys.Left => () => Core?.GoBack(),
            Keys.Alt | Keys.Right => () => Core?.GoForward(),
            Keys.F11 => () => SetFullScreen(!_fullScreen),
            _ when (keys & Keys.Modifiers) == Keys.Control && (keys & Keys.KeyCode) is >= Keys.D1 and <= Keys.D9
                => () => JumpToTab((keys & Keys.KeyCode) - Keys.D1),
            _ => null,
        };
        if (action is null) return false;

        BeginInvoke(action); // Evita cerrar una vista desde dentro de su propio evento.
        return true;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        HandleShortcut(keyData) || base.ProcessCmdKey(ref msg, keyData);

    // Ejecuta una tarea sin que un error inesperado cierre el navegador.
    private async void Run(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            if (IsDisposed) Errors.Log(ex);
            else Errors.Report(ex);
        }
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
                $"Hay una versión nueva (compilación {update.Build}). Se descargará, se instalará y el navegador "
                + "se reiniciará; tus pestañas se volverán a abrir. ¿Actualizar ahora?",
                "LarpOptimized", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) return;

            silent = false;
            Text = "Descargando actualización… - LarpOptimized";
            var installer = await Updater.DownloadAsync(update);
            if (IsDisposed) return;

            Process.Start(new ProcessStartInfo(installer, "/SILENT /NORESTART /relaunch=1") { UseShellExecute = true });
            _settings.RestoreOnce = true;
            SaveSettings();
            Close();
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException
            or InvalidDataException or System.Text.Json.JsonException or KeyNotFoundException
            or UnauthorizedAccessException or Win32Exception)
        {
            if (silent || IsDisposed) return;

            var reason = ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.NotFound }
                ? "Todavía no hay una versión estable disponible para descargar."
                : ex.Message;
            MessageBox.Show(this, "No se pudo actualizar.\n" + reason, "LarpOptimized");
            UpdateWindowTitle();
        }
        finally
        {
            _updating = false;
        }
    }
}
