using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

namespace LarpOptimized;

internal sealed class MainForm : Form
{
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill, ShowToolTips = true };
    private readonly TextBox _address = new() { Anchor = AnchorStyles.Left | AnchorStyles.Right };
    private readonly Button _back = CreateButton("←");
    private readonly Button _forward = CreateButton("→");
    private readonly Button _reload = CreateButton("⟳");
    private readonly Button _newTab = CreateButton("+");
    private readonly Button _closeTab = CreateButton("✕");
    private readonly System.Windows.Forms.Timer _suspendTimer = new() { Interval = 5000 };
    private readonly TimeSpan _suspendDelay;
    private CoreWebView2Environment? _environment;
    private bool _engineFailed;

    public MainForm(TimeSpan suspendDelay)
    {
        _suspendDelay = suspendDelay;

        Text = "LarpOptimized";
        using (var icon = typeof(MainForm).Assembly.GetManifestResourceStream("logo.ico"))
        {
            if (icon is not null) Icon = new Icon(icon);
        }

        ClientSize = new Size(1100, 700);
        StartPosition = FormStartPosition.CenterScreen;

        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 6,
            RowCount = 1,
        };
        for (var column = 0; column < 6; column++)
        {
            toolbar.ColumnStyles.Add(column == 3
                ? new ColumnStyle(SizeType.Percent, 100)
                : new ColumnStyle(SizeType.AutoSize));
        }
        toolbar.Controls.AddRange([_back, _forward, _reload, _address, _newTab, _closeTab]);

        Controls.Add(_tabs);
        Controls.Add(toolbar);

        _back.Click += (_, _) => ActiveTab?.View.CoreWebView2?.GoBack();
        _forward.Click += (_, _) => ActiveTab?.View.CoreWebView2?.GoForward();
        _reload.Click += (_, _) => ActiveTab?.View.CoreWebView2?.Reload();
        _newTab.Click += async (_, _) => await OpenBlankTabAsync();
        _closeTab.Click += (_, _) => CloseActiveTab();
        _address.KeyDown += OnAddressKeyDown;
        _tabs.SelectedIndexChanged += (_, _) => ShowSelectedTab();
        _tabs.MouseUp += OnTabsMouseUp;
        _suspendTimer.Tick += async (_, _) => await SuspendIdleTabsAsync();
        Shown += async (_, _) => await StartAsync();
    }

    private BrowserTab? ActiveTab => _tabs.SelectedTab as BrowserTab;

    private static Button CreateButton(string text) =>
        new() { Text = text, AutoSize = true, MinimumSize = new Size(36, 0), TabStop = false };

    private async Task StartAsync()
    {
        try
        {
            // La carpeta junto al .exe puede no permitir escritura, así que se usa AppData.
            var userData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "LarpOptimized",
                "WebView2");
            _environment = await CoreWebView2Environment.CreateAsync(userDataFolder: userData);
        }
        catch (Exception ex)
        {
            var message = ex is WebView2RuntimeNotFoundException
                ? "Falta Microsoft Edge WebView2 Runtime. Instálalo desde:\nhttps://developer.microsoft.com/microsoft-edge/webview2/"
                : "No se pudo iniciar el motor del navegador:\n" + ex.Message;
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
            return;
        }

        _suspendTimer.Start();
        await OpenBlankTabAsync();
    }

    private async Task OpenBlankTabAsync()
    {
        var tab = await OpenTabAsync();
        if (tab is not null && tab == ActiveTab) FocusAddressBar();
    }

    private async Task<BrowserTab?> OpenTabAsync()
    {
        if (_environment is null) return null;

        var tab = new BrowserTab();
        _tabs.TabPages.Add(tab);
        _tabs.SelectedTab = tab;
        ShowSelectedTab();

        try
        {
            await tab.View.EnsureCoreWebView2Async(_environment);
        }
        catch (Exception ex)
        {
            if (tab.IsDisposed) return null; // Se cerró mientras cargaba.

            MessageBox.Show(this, "No se pudo abrir la pestaña:\n" + ex.Message, Text);
            CloseTab(tab);
            return null;
        }

        if (tab.IsDisposed) return null;

        Subscribe(tab, tab.View.CoreWebView2);
        return tab;
    }

    private void Subscribe(BrowserTab tab, CoreWebView2 core)
    {
        core.DocumentTitleChanged += (_, _) => tab.SetTitle(core.DocumentTitle);
        core.SourceChanged += (_, _) => { if (tab == ActiveTab) UpdateToolbar(); };
        core.HistoryChanged += (_, _) => { if (tab == ActiveTab) UpdateToolbar(); };
        core.WindowCloseRequested += (_, _) => BeginInvoke(() => CloseTab(tab));
        core.NewWindowRequested += OnNewWindowRequested;
        core.ProcessFailed += (_, e) =>
        {
            var kind = e.ProcessFailedKind;
            BeginInvoke(() => OnProcessFailed(tab, kind));
        };
        tab.View.KeyDown += (_, e) => e.Handled = HandleShortcut(e.KeyData);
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
            _suspendTimer.Stop();
            MessageBox.Show(this, "El motor del navegador se cerró. LarpOptimized se va a reiniciar.", Text);
            Application.Restart();
        }
        else if (kind == CoreWebView2ProcessFailedKind.RenderProcessExited && !tab.IsDisposed)
        {
            tab.SetTitle("La página falló, recárgala");
        }
    }

    private void CloseActiveTab()
    {
        if (ActiveTab is { } tab) CloseTab(tab);
    }

    private void CloseTab(BrowserTab tab)
    {
        var index = _tabs.TabPages.IndexOf(tab);
        if (index < 0) return;

        if (_tabs.TabPages.Count == 1)
        {
            Close();
            return;
        }

        if (tab == ActiveTab) _tabs.SelectedIndex = index == 0 ? 1 : index - 1;
        _tabs.TabPages.Remove(tab);
        tab.Dispose();
        ShowSelectedTab();
    }

    private void ShowSelectedTab()
    {
        var selected = ActiveTab;
        foreach (BrowserTab tab in _tabs.TabPages)
        {
            if (tab != selected) tab.Deactivate();
        }

        selected?.Activate();
        UpdateToolbar();
    }

    private void UpdateToolbar()
    {
        var core = ActiveTab?.View.CoreWebView2;
        _back.Enabled = core?.CanGoBack == true;
        _forward.Enabled = core?.CanGoForward == true;
        _reload.Enabled = core is not null;
        _address.Text = core is null || core.Source == "about:blank" ? "" : core.Source;
    }

    private async Task SuspendIdleTabsAsync()
    {
        foreach (var tab in _tabs.TabPages.OfType<BrowserTab>().ToList())
        {
            if (tab.IsDisposed) continue;

            try
            {
                await tab.SuspendIfIdleAsync(_suspendDelay);
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException)
            {
                // La pestaña se cerró o falló en este momento; se reintenta en el siguiente ciclo.
            }
        }
    }

    private void OnAddressKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;

        e.SuppressKeyPress = true;
        var core = ActiveTab?.View.CoreWebView2;
        if (core is null || string.IsNullOrWhiteSpace(_address.Text)) return;

        try
        {
            core.Navigate(AddressParser.ToUrl(_address.Text));
            ActiveTab?.View.Focus();
        }
        catch (ArgumentException)
        {
            MessageBox.Show(this, "Esa dirección no es válida.", Text);
        }
    }

    private void OnTabsMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Middle) return;

        for (var i = 0; i < _tabs.TabPages.Count; i++)
        {
            if (_tabs.GetTabRect(i).Contains(e.Location))
            {
                CloseTab((BrowserTab)_tabs.TabPages[i]);
                return;
            }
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
            Keys.Control | Keys.W => CloseActiveTab,
            Keys.Control | Keys.L => FocusAddressBar,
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
        if (disposing) _suspendTimer.Dispose();
        base.Dispose(disposing);
    }
}
