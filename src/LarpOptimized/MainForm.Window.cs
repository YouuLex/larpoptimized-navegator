using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

namespace LarpOptimized;

// La ventana: sin la barra de título de Windows (las pestañas ocupan su lugar) y con la memoria
// en uso junto al botón de minimizar.
internal sealed partial class MainForm
{
    private const int WmNcCalcSize = 0x0083;
    private const int WmNcHitTest = 0x0084;

    private readonly ContextMenuStrip _memoryMenu = new();
    private readonly System.Windows.Forms.Timer _memoryTimer = new() { Interval = 3000 };
    private MemoryUse? _memory;

    private bool OwnTitleBar => FormBorderStyle == FormBorderStyle.Sizable;

    // Grosor del borde que Windows deja fuera de la pantalla al maximizar.
    private int FrameHeight => GetSystemMetricsForDpi(33 /* SM_CYSIZEFRAME */, (uint)DeviceDpi)
        + GetSystemMetricsForDpi(92 /* SM_CXPADDEDBORDER */, (uint)DeviceDpi);

    protected override void WndProc(ref Message m)
    {
        if (_showMessage != 0 && m.Msg == _showMessage)
        {
            BringToUser();
            Run(OpenBlankTabAsync);
        }

        if (m.Msg == WmNcCalcSize && OwnTitleBar)
        {
            // Windows calcula los bordes; después se recupera la franja del título.
            // El primer rectángulo del mensaje es el de la ventana: izquierda, arriba…
            var top = Marshal.ReadInt32(m.LParam, 4);
            base.WndProc(ref m);
            Marshal.WriteInt32(m.LParam, 4, IsZoomed(Handle) ? top + FrameHeight : top);
            return;
        }

        base.WndProc(ref m);

        // La barra de pestañas deja pasar lo que debe comportarse como título o como borde.
        if (m.Msg == WmNcHitTest && OwnTitleBar && m.Result == 1 /* HTCLIENT */)
        {
            var at = (long)m.LParam;
            var point = PointToClient(new Point((short)at, (short)(at >> 16)));
            var corner = LogicalToDeviceUnits(12);
            m.Result = WindowState != FormWindowState.Maximized && point.Y < LogicalToDeviceUnits(5)
                ? point.X < corner ? 13 : point.X >= ClientSize.Width - corner ? 14 : 12 // Borde superior.
                : 2; // HTCAPTION
        }
    }

    // Sin título, la ventana mide menos de lo que WinForms calcula a partir del contenido.
    protected override Size SizeFromClientSize(Size clientSize)
    {
        var size = base.SizeFromClientSize(clientSize);
        if (OwnTitleBar) size.Height -= GetSystemMetricsForDpi(4 /* SM_CYCAPTION */, (uint)DeviceDpi) + FrameHeight;
        return size;
    }

    private void BuildWindow()
    {
        _strip.MemoryClicked += () =>
        {
            // Si este mismo clic acaba de cerrar su menú, no se vuelve a abrir.
            var dismissed = _dismissedBy == _strip.MemoryButton;
            _dismissedBy = null;
            if (!dismissed) ShowMemoryMenu();
        };
        _strip.MemoryButton.MouseUp += (_, _) => _dismissedBy = null;
        _memoryMenu.Closed += ReturnToPage;
        _memoryMenu.Closed += (_, _) => _strip.SetMemoryMenuOpen(false);
        _memoryTimer.Tick += (_, _) => UpdateMemory();
        SizeChanged += (_, _) => _strip.SetMaximized(WindowState == FormWindowState.Maximized);
        Shown += (_, _) =>
        {
            _strip.SetMaximized(WindowState == FormWindowState.Maximized);
            _memoryTimer.Start();
        };
    }

    // Minimizada no se mide: nadie lo ve.
    private void UpdateMemory()
    {
        if (WindowState == FormWindowState.Minimized || _environment is null) return;

        var engine = new Dictionary<int, EngineRole>();
        try
        {
            foreach (var process in _environment.GetProcessInfos())
            {
                engine[process.ProcessId] = process.Kind switch
                {
                    CoreWebView2ProcessKind.Renderer => EngineRole.Page,
                    CoreWebView2ProcessKind.Gpu => EngineRole.Graphics,
                    _ => EngineRole.Other,
                };
            }
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            return; // El motor se está cerrando.
        }

        _memory = MemoryMonitor.Measure(engine);
        if (_memory is not null) _strip.SetMemory(_memory.Total);
    }

    private void ShowMemoryMenu()
    {
        UpdateMemory();
        while (_memoryMenu.Items.Count > 0) _memoryMenu.Items[0].Dispose();

        var items = _memoryMenu.Items;
        void Info(string text) => items.Add(new ToolStripMenuItem(text) { Enabled = false });
        static string Megabytes(long bytes) => $"{bytes / (1024 * 1024):N0} MB";

        if (_memory is { } use)
        {
            Info($"Total del navegador: {Megabytes(use.Total)}");
            Info($"    Páginas abiertas: {Megabytes(use.Pages)}");
            Info($"    Gráficos y video: {Megabytes(use.Graphics)}");
            Info($"    Motor web: {Megabytes(use.Engine)}");
            Info($"    Ventana y menús: {Megabytes(use.App)}");
        }

        var resting = _tabs.Count(t => t.IsSuspended || t.DeferredUrl is not null);
        Info($"Pestañas en reposo: {resting} de {_tabs.Count}");
        items.Add(new ToolStripSeparator());
        AddItem(items, "Liberar memoria ahora", "", () => Run(FreeMemoryAsync));
        AddItem(items, "Ver el detalle por pestaña…", "", () => Core?.OpenTaskManagerWindow()).Enabled = Core is not null;

        if (_menuRenderer is not null) ThemeMenu(_memoryMenu, _menuRenderer);
        _menuButton.Focus(); // Como en los demás menús: el teclado no debe quedarse en la página.
        _menuOwner = _strip.MemoryButton;
        _strip.SetMemoryMenuOpen(true);
        _memoryMenu.Show(_strip.MemoryButton, new Point(_strip.MemoryButton.Width, _strip.MemoryButton.Height),
            ToolStripDropDownDirection.BelowLeft);
    }

    private async Task FreeMemoryAsync()
    {
        await SuspendIdleTabsAsync(TimeSpan.Zero);
        await Task.Delay(1500); // Windows tarda un momento en recuperar la memoria.
        if (!IsDisposed) UpdateMemory();
    }

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);
}
