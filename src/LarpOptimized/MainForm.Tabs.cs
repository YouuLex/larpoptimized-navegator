using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

namespace LarpOptimized;

// Ciclo de vida de las pestañas y del motor web.
internal sealed partial class MainForm
{
    private int _ticks;
    private bool _suspending;
    private bool _settingsChanged;

    private TimeSpan SuspendDelay =>
        _suspendOverride ?? TimeSpan.FromMinutes(_settings.BatterySaver ? 1 : 5);

    private async Task StartAsync()
    {
        try
        {
            _store = new DataStore(_folder);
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
        await OpenBlankTabAsync();

        // Se comprueba una sola vez, un poco después de arrancar para no retrasar el inicio.
        await Task.Delay(TimeSpan.FromSeconds(8));
        if (!IsDisposed) await CheckForUpdatesAsync(silent: true);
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
        if (!_closed.TryPop(out var url)) return;

        var tab = await OpenTabAsync();
        if (tab is not null) TryNavigate(tab, url);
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
            if (tab.IsClosed) return null;

            Subscribe(tab, tab.View.CoreWebView2);
        }
        catch (Exception ex)
        {
            if (tab.IsClosed) return null; // Se cerró mientras cargaba.

            Errors.Log(ex);
            MessageBox.Show(this, "No se pudo abrir la pestaña:\n" + ex.Message, "LarpOptimized");
            CloseTab(tab);
            return null;
        }

        if (tab == _active) UpdateToolbar();
        return tab;
    }

    private void Subscribe(BrowserTab tab, CoreWebView2 core)
    {
        // Contraseñas: las guarda cifradas el propio motor, previa confirmación del usuario.
        core.Settings.IsPasswordAutosaveEnabled = true;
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
        core.NavigationCompleted += (_, _) =>
        {
            tab.SetLoading(false);
            if (tab == _active) UpdateToolbar();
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
        core.WindowCloseRequested += (_, _) => BeginInvoke(() => CloseTab(tab));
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
            var url = SearchTarget(e.Uri[HomePage.SearchPrefix.Length..]);
            BeginInvoke(() => { if (!tab.IsClosed) core.Navigate(url); });
            return;
        }

        // NavigateToString llega como "data:"; solo la página de inicio se carga así desde el programa.
        tab.IsHome = e.Uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase);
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
            tab.SetTitle("La página falló, recárgala");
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

        if (!_engineFailed && tab.View.CoreWebView2?.Source is { } url && IsWeb(url)) _closed.Push(url);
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

    private void SaveData()
    {
        _store?.SaveHistory();
        if (!_settingsChanged) return;

        _settings.Save(_folder);
        _settingsChanged = false;
    }
}
