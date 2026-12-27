using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace LarpOptimized;

// Una pestaña: su vista web y su estado de suspensión.
internal sealed class BrowserTab : TabPage
{
    private const int MaxTitleLength = 25;
    private string _title = "Nueva pestaña";
    private bool _showAsSuspended;

    public BrowserTab()
    {
        Controls.Add(View);
        UpdateText();
    }

    public WebView2 View { get; } = new() { Dock = DockStyle.Fill };

    public bool IsActive { get; private set; } = true;

    public DateTime InactiveSince { get; private set; }

    public void SetTitle(string title)
    {
        _title = string.IsNullOrWhiteSpace(title) ? "Nueva pestaña" : title;
        UpdateText();
    }

    public void Activate()
    {
        IsActive = true;
        View.Visible = true;
        Wake();
    }

    public void Deactivate()
    {
        if (!IsActive) return;

        IsActive = false;
        InactiveSince = DateTime.UtcNow;
        View.Visible = false; // WebView2 solo permite suspender vistas ocultas.
    }

    public async Task SuspendIfIdleAsync(TimeSpan delay)
    {
        var core = View.CoreWebView2;
        if (IsActive || core is null || DateTime.UtcNow - InactiveSince < delay) return;
        if (core.IsSuspended || core.IsDocumentPlayingAudio) return;

        if (!await core.TrySuspendAsync() || IsDisposed) return;

        // El usuario pudo volver a la pestaña mientras se suspendía.
        if (IsActive)
        {
            Wake();
            return;
        }

        core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
        _showAsSuspended = true;
        UpdateText();
    }

    private void Wake()
    {
        if (View.CoreWebView2 is { } core)
        {
            if (core.IsSuspended) core.Resume();
            core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
        }

        _showAsSuspended = false;
        UpdateText();
    }

    private void UpdateText()
    {
        var title = _title.Length > MaxTitleLength ? _title[..MaxTitleLength] + "…" : _title;
        Text = _showAsSuspended ? "zZ " + title : title;
        ToolTipText = _title;
    }
}
