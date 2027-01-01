using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace LarpOptimized;

// Ciclo de vida de las pestañas y del motor web.
internal sealed partial class MainForm
{
    private int _ticks;
    private bool _suspending;
    private bool _settingsChanged;
    private Session? _previous;
    private bool _ready;

    private TimeSpan SuspendDelay =>
        _suspendOverride ?? TimeSpan.FromMinutes(SaverOn ? 1 : 5);

    private async Task StartAsync()
    {
        // Desde el principio: un enlace puede llegar mientras el motor arranca.
        Run(() => Links.ListenAsync(OnLinkReceived, _closing.Token));

        try
        {
            _store = new DataStore(_folder);
            _previous = _store.LoadSession();
            TrimIcons();
            var options = new CoreWebView2EnvironmentOptions
            {
                AdditionalBrowserArguments = Settings.VideoModes.GetValueOrDefault(
                    _settings.VideoMode, Settings.VideoModes["Normal"]),
            };

            // La carpeta junto al .exe puede no permitir escritura, así que se usa AppData.
            _environment = await CoreWebView2Environment.CreateAsync(
                null, Path.Combine(_folder, "WebView2"), options);
        }
        catch (Exception ex)
        {
            Errors.Log(ex);
            var message = ex is WebView2RuntimeNotFoundException
                ? "Falta Microsoft Edge WebView2 Runtime. Instálalo desde:\nhttps://developer.microsoft.com/microsoft-edge/webview2/"
                : "No se pudo iniciar el navegador:\n" + ex.Message;
            MessageBox.Show(this, message, "LarpOptimized", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
            return;
        }

        _timer.Start();

        // Si el motor se cayó o se acaba de actualizar, las pestañas se recuperan solas.
        var restore = _recovered || _settings.RestoreOnStart || _settings.RestoreOnce;
        if (_settings.RestoreOnce)
        {
            _settings.RestoreOnce = false;
            SaveSettings();
        }

        if (restore && _previous is not null) RestoreSession();
        else if (_pendingLinks.Count == 0) await OpenBlankTabAsync();

        _ready = true;
        foreach (var link in _pendingLinks.ToList()) await OpenLinkAsync(link);
        _pendingLinks.Clear();

        // Se comprueba una sola vez, un poco después de arrancar para no retrasar el inicio.
        await Task.Delay(TimeSpan.FromSeconds(8));
        if (!IsDisposed) await CheckForUpdatesAsync(silent: true);
    }

    private async Task OpenLinkAsync(string url)
    {
        var tab = await OpenTabAsync();
        if (tab is not null) TryNavigate(tab, url);
    }

    private void OnLinkReceived(string url)
    {
        BringToUser();
        if (_ready) Run(() => OpenLinkAsync(url));
        else _pendingLinks.Add(url);
    }

    private async Task OpenBlankTabAsync()
    {
        var tab = await OpenTabAsync();
        if (tab is null) return;

        // Algo escrito mientras la pestaña arrancaba.
        if (tab.PendingUrl is { } pending)
        {
            tab.PendingUrl = null;
            TryNavigate(tab, pending);
            return;
        }

        ShowHome(tab);
        if (tab == _active && !_address.Modified) FocusAddressBar();
    }

    private async Task ReopenTabAsync()
    {
        if (!_closed.TryPop(out var url))
        {
            RestoreSession(); // Sin pestañas cerradas en esta sesión, vuelve la anterior.
            return;
        }

        var tab = await OpenTabAsync();
        if (tab is not null) TryNavigate(tab, url);
    }

    private async Task<BrowserTab?> OpenTabAsync()
    {
        if (_environment is null) return null;

        var tab = CreateTab();
        SelectTab(tab);
        return await StartTabAsync(tab) ? tab : null;
    }

    private BrowserTab CreateTab()
    {
        var tab = new BrowserTab();
        ApplyPageTheme(tab);
        tab.Changed += () => OnTabChanged(tab);
        _tabs.Add(tab);
        _content.Controls.Add(tab.View);
        return tab;
    }

    // Arranca el motor de una pestaña. Devuelve false si se cerró o falló.
    private async Task<bool> StartTabAsync(BrowserTab tab)
    {
        try
        {
            await tab.View.EnsureCoreWebView2Async(_environment);
            if (tab.IsClosed) return false;

            Subscribe(tab, tab.View.CoreWebView2);
            await WatchCertificateAsync(tab, tab.View.CoreWebView2);
            await ProtectVideoAsync(tab); // Antes de la primera navegación.
            if (tab.IsClosed) return false;
        }
        catch (Exception ex)
        {
            if (tab.IsClosed) return false; // Se cerró mientras cargaba.

            Errors.Log(ex);
            MessageBox.Show(this, "No se pudo abrir la pestaña:\n" + ex.Message, "LarpOptimized");
            CloseTab(tab);
            return false;
        }

        if (tab == _active) UpdateToolbar();
        return true;
    }

    // Si alguien decide continuar pese a un aviso de certificado, el motor lo recuerda varios días y la
    // dirección sigue empezando por https. Se le pregunta el estado real para no mostrar un candado.
    private async Task WatchCertificateAsync(BrowserTab tab, CoreWebView2 core)
    {
        try
        {
            var security = core.GetDevToolsProtocolEventReceiver("Security.visibleSecurityStateChanged");
            security.DevToolsProtocolEventReceived += (_, e) =>
            {
                var bad = HasCertificateError(e.ParameterObjectAsJson);
                if (bad == tab.BadCertificate) return;

                tab.BadCertificate = bad;
                if (tab == _active) BeginInvoke(UpdateToolbar);
            };
            tab.CertificateEvents = security;
            await core.CallDevToolsProtocolMethodAsync("Security.enable", "{}");
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException)
        {
            Errors.Log(ex); // Sin este aviso la pestaña funciona igual.
        }
    }

    private static bool HasCertificateError(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty("visibleSecurityState", out var state)
                && state.TryGetProperty("certificateSecurityState", out var certificate)
                && certificate.TryGetProperty("certificateNetworkError", out var error)
                && error.GetString() is { Length: > 0 };
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    // Las pestañas recuperadas no arrancan el motor ni cargan nada hasta que se abren.
    private void RestoreSession()
    {
        if (_environment is null || _previous is not { } session) return;
        _previous = null;

        var blank = _tabs.Count == 1 && !IsWeb(_tabs[0].Url) ? _tabs[0] : null;
        var restored = new List<BrowserTab>();
        foreach (var entry in session.Tabs)
        {
            var tab = CreateTab();
            tab.Deactivate();
            tab.Url = tab.DeferredUrl = entry.Url;
            tab.SetTitle(entry.Title);
            restored.Add(tab);
        }

        SelectTab(restored[Math.Clamp(session.Active, 0, restored.Count - 1)]);
        if (blank is not null) CloseTab(blank);
    }

    private async Task LoadDeferredAsync(BrowserTab tab)
    {
        if (tab.DeferredUrl is not { } url) return;

        tab.DeferredUrl = null;
        if (await StartTabAsync(tab)) TryNavigate(tab, tab.PendingUrl ?? url);
        tab.PendingUrl = null;
    }

    private void Subscribe(BrowserTab tab, CoreWebView2 core)
    {
        // Las contraseñas las gestiona el navegador (MainForm.Passwords.cs), no el motor.
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.WebMessageReceived += (_, e) => OnLoginMessage(tab, e);
        core.WebMessageReceived += (_, e) => OnHomeMessage(tab, e);
        core.DOMContentLoaded += async (_, _) => await PreparePasswordsAsync(core);
        core.DOMContentLoaded += (_, _) => ContinueTranslation(tab, core);
        ApplyProtection(core);
        ApplyPageTheme(tab);

        foreach (var domain in AdBlocker.Domains)
        {
            foreach (var filter in new[] { $"*://{domain}/*", $"*://*.{domain}/*" })
            {
                core.AddWebResourceRequestedFilter(
                    filter, CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
            }
        }

        core.WebResourceRequested += (_, e) => BlockAd(tab, e);
        core.NavigationStarting += (_, e) => OnNavigationStarting(tab, core, e);
        core.NavigationCompleted += (_, e) =>
        {
            tab.SetLoading(false);
            // Una página de error sin respuesta no trae icono: no debe quedarse el del sitio anterior.
            if (!e.IsSuccess && e.HttpStatusCode == 0 && e.WebErrorStatus
                is not (CoreWebView2WebErrorStatus.OperationCanceled or CoreWebView2WebErrorStatus.ConnectionAborted))
            {
                tab.SetIcon(null);
            }

            if (tab == _active) UpdateToolbar();
            if (tab.IsHome) Run(() => SyncHomeAsync(tab)); // Al volver con Atrás puede estar desactualizada.
        };
        core.DOMContentLoaded += async (_, _) =>
        {
            if (tab.IsHome || !IsBlocking(tab.PageHost)) return;

            try { await core.ExecuteScriptAsync(AdBlocker.HideScript); }
            catch (Exception ex) when (ex is COMException or InvalidOperationException) { }
        };
        core.DocumentTitleChanged += (_, _) =>
        {
            tab.SetTitle(core.DocumentTitle);
            if (IsWeb(core.Source)) _store?.SetTitle(core.Source, core.DocumentTitle);
        };
        core.SourceChanged += (_, _) =>
        {
            tab.Url = core.Source;
            ApplyPageTheme(tab);
            if (IsWeb(core.Source)) _store?.AddVisit(core.Source, core.DocumentTitle);
            if (tab == _active) UpdateToolbar();
        };
        core.HistoryChanged += (_, _) => { if (tab == _active) UpdateToolbar(); };
        core.FaviconChanged += async (_, _) => await LoadIconAsync(tab, core);
        core.IsDocumentPlayingAudioChanged += (_, _) => tab.SetAudio(core.IsDocumentPlayingAudio, core.IsMuted);
        core.IsMutedChanged += (_, _) => tab.SetAudio(core.IsDocumentPlayingAudio, core.IsMuted);
        core.ContainsFullScreenElementChanged += (_, _) =>
        {
            if (tab == _active) SetFullScreen(core.ContainsFullScreenElement);
        };
        core.WindowCloseRequested += (_, _) => BeginInvoke(() =>
        {
            // Una ventana de inicio de sesión que se cierra sola no debe llevarse el aviso de guardar.
            var offer = tab.Offer;
            CloseTab(tab);
            if (offer is null || _active is not { } next) return;

            next.Offer = offer;
            UpdateToolbar();
        });
        core.NewWindowRequested += OnNewWindowRequested;
        core.ProcessFailed += (_, e) =>
        {
            var kind = e.ProcessFailedKind;
            BeginInvoke(() => OnProcessFailed(tab, kind));
        };
        tab.View.KeyDown += (_, e) => e.Handled = HandleShortcut(e.KeyData);
        tab.View.GotFocus += (_, _) => CloseMenus();
    }

    private void OnNavigationStarting(BrowserTab tab, CoreWebView2 core, CoreWebView2NavigationStartingEventArgs e)
    {
        if (e.Uri.StartsWith(HomePage.SearchPrefix, StringComparison.Ordinal))
        {
            e.Cancel = true;
            // Es el buscador de la página de inicio; una web no puede usarlo.
            if (!tab.IsHome) return;

            var url = SearchTarget(e.Uri[HomePage.SearchPrefix.Length..]);
            BeginInvoke(() => { if (!tab.IsClosed) core.Navigate(url); });
            return;
        }

        if (e.Uri == HomePage.CustomizeUrl)
        {
            e.Cancel = true;
            // Solo desde la página de inicio: una web no puede abrir este menú.
            if (tab == _active && IsShowingHome(tab)) BeginInvoke(ShowHomeMenu);
            return;
        }

        // NavigateToString llega como "data:"; solo la página de inicio se carga así desde el programa.
        tab.IsHome = e.Uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase);
        tab.EditingHome = tab.OrganizeNext && tab.IsHome;
        tab.OrganizeNext = false;
        tab.PageHost = Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) ? uri.Host : "";
        tab.Blocked = 0;
        tab.SetLoading(true);
        if (tab == _active) UpdateToolbar();
    }

    private bool IsBlocking(string pageHost) =>
        _settings.BlockAds && !_settings.AllowedSites.Contains(AdBlocker.Site(pageHost));

    private void BlockAd(BrowserTab tab, CoreWebView2WebResourceRequestedEventArgs e)
    {
        if (_environment is null || !IsBlocking(tab.PageHost)
            || !AdBlocker.ShouldBlock(e.Request.Uri, tab.PageHost))
        {
            return;
        }

        e.Response = _environment.CreateWebResourceResponse(null, 403, "Blocked", "");
        tab.Blocked++;
        _settings.BlockedTotal++;
        _settingsChanged = true;
        if (tab == _active) _shield.Invalidate();
    }

    // Protección contra rastreo integrada en el motor, además de la lista propia.
    private void ApplyProtection(CoreWebView2 core) =>
        core.Profile.PreferredTrackingPreventionLevel = _settings.BlockAds
            ? CoreWebView2TrackingPreventionLevel.Strict
            : CoreWebView2TrackingPreventionLevel.Balanced;

    private static bool IsWeb(string url) =>
        url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

    // Lo escrito en el buscador de inicio; desde ahí solo se abren direcciones web.
    private string SearchTarget(string query)
    {
        var text = Uri.UnescapeDataString(query.Replace('+', ' '));
        var url = AddressParser.ToUrl(text, _settings.SearchEngine);
        return IsWeb(url) ? url : AddressParser.Search(text, _settings.SearchEngine);
    }

    private async Task LoadIconAsync(BrowserTab tab, CoreWebView2 core)
    {
        try
        {
            var page = core.Source;
            using var stream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
            if (tab.IsClosed) return;

            using var image = Image.FromStream(stream);
            tab.SetIcon(new Bitmap(image));
            // Sin logo propio el motor devuelve un globo genérico: ese no se guarda, se usa la inicial.
            if (IsWeb(page) && page == core.Source && core.FaviconUri.Length > 0) _icons.Save(page, image);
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
        try
        {
            await Task.Yield(); // Sale del evento antes de crear otra vista.

            var tab = await OpenTabAsync();
            if (tab is not null) e.NewWindow = tab.View.CoreWebView2;
        }
        catch (Exception ex)
        {
            Errors.Report(ex);
        }
    }

    private void OnProcessFailed(BrowserTab tab, CoreWebView2ProcessFailedKind kind)
    {
        if (kind == CoreWebView2ProcessFailedKind.RenderProcessExited && !tab.IsClosed)
        {
            tab.SetTitle("La página dejó de responder");
            return;
        }

        if (kind != CoreWebView2ProcessFailedKind.BrowserProcessExited || _engineFailed) return;

        _engineFailed = true;
        _timer.Stop();
        SaveData();

        if (_recovered) // Ya se reinició una vez: no se entra en un bucle.
        {
            MessageBox.Show(this, "El motor del navegador volvió a cerrarse. Cierra y abre LarpOptimized.", "LarpOptimized");
            return;
        }

        MessageBox.Show(this, "El motor del navegador se cerró. LarpOptimized se va a reiniciar.", "LarpOptimized");
        Program.ReleaseInstance();
        Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--recuperado") { UseShellExecute = true });
        Close();
    }

    private void SelectTab(BrowserTab tab)
    {
        if (_active != tab)
        {
            SetFullScreen(false);
            _suggestions.Hide();
            _address.Modified = false;
        }

        _active = tab;
        foreach (var other in _tabs)
        {
            if (other != tab) other.Deactivate();
        }

        tab.Activate();
        _strip.Reveal(tab);
        UpdateToolbar();
        Run(() => ProtectVideoAsync(tab)); // Por si cambió el bloqueador mientras estaba en reposo.
        if (tab.IsHome) Run(() => SyncHomeAsync(tab));
        if (tab.DeferredUrl is not null) Run(() => LoadDeferredAsync(tab));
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

        if (IsWeb(tab.Url)) _closed.Push(tab.Url);
        _tabs.RemoveAt(index);

        // Pasa a la de la derecha, que queda en el mismo sitio: la X se puede pulsar varias veces seguidas.
        if (tab == _active) SelectTab(_tabs[Math.Min(index, _tabs.Count - 1)]);

        _content.Controls.Remove(tab.View);
        tab.Dispose();
        _strip.Invalidate();
    }

    private void CloseOtherTabs(BrowserTab keep)
    {
        SelectTab(keep);
        foreach (var tab in _tabs.Where(t => t != keep).ToList()) CloseTab(tab);
    }

    // Ctrl+1 a Ctrl+8 van a esa posición; Ctrl+9, a la última.
    private void JumpToTab(int position)
    {
        if (position == 8) position = _tabs.Count - 1;
        if (position < _tabs.Count) SelectTab(_tabs[position]);
    }

    private void CycleTab(int step)
    {
        if (_active is null) return;

        SelectTab(_tabs[(_tabs.IndexOf(_active) + step + _tabs.Count) % _tabs.Count]);
    }

    private async Task OnTimerAsync()
    {
        if (++_ticks % 6 == 0) SaveData(); // Cada 30 s, para no escribir en disco sin parar.
        if (WindowState != FormWindowState.Minimized && _active is { IsHome: true }) Run(RefreshWeatherAsync);
        if (_suspending) return;

        _suspending = true;
        try
        {
            await SuspendIdleTabsAsync(SuspendDelay);
        }
        finally
        {
            _suspending = false;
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

    // Sin páginas abiertas se conserva la sesión guardada.
    private void SaveSession()
    {
        var open = _tabs.Where(t => IsWeb(t.Url)).ToList();
        if (open.Count == 0) return;

        var entries = open.Select(t => new Entry(t.Url, t.Title, default)).ToList();
        _store?.SaveSession(new Session(entries, Math.Max(0, open.FindIndex(t => t == _active))));
    }

    private void SaveData()
    {
        _store?.SaveHistory();
        SaveSession();
        if (!_settingsChanged) return;

        _settings.Save(_folder);
        _settingsChanged = false;
    }
}
