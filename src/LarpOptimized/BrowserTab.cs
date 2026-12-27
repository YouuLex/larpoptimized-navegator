using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace LarpOptimized;

// Una pestaña: su vista web y su estado.
internal sealed class BrowserTab : IDisposable
{
    // Vídeo o audio ya empezado (aunque esté en pausa o silenciado) en la página principal.
    private const string HasStartedMedia =
        "Array.from(document.querySelectorAll('video,audio')).some(m => !m.ended && m.currentTime > 0)";

    public WebView2 View { get; } = new() { Dock = DockStyle.Fill };

    public string Title { get; private set; } = "Nueva pestaña";
    public Image? Icon { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool IsSuspended { get; private set; }
    public bool IsLoading { get; set; }
    public bool IsHome { get; set; }
    public bool IsClosed { get; private set; }
    public DateTime InactiveSince { get; private set; }

    // Avisa a la barra de pestañas de que hay que redibujar.
    public event Action? Changed;

    public void SetTitle(string title)
    {
        Title = string.IsNullOrWhiteSpace(title) || title == "about:blank" ? "Nueva pestaña" : title;
        Changed?.Invoke();
    }

    public void SetIcon(Image? icon)
    {
        Icon?.Dispose();
        Icon = icon;
        Changed?.Invoke();
    }

    public void Activate()
    {
        IsActive = true;
        View.Visible = true;
        View.BringToFront();
        Wake();
    }

    public void Deactivate()
    {
        if (!IsActive) return;

        IsActive = false;
        InactiveSince = DateTime.UtcNow;

        // Ocultar una vista con sonido puede trabar el vídeo al volver: se deja detrás de la activa.
        if (View.CoreWebView2?.IsDocumentPlayingAudio != true) View.Visible = false;
    }

    public async Task SuspendIfIdleAsync(TimeSpan delay)
    {
        var core = View.CoreWebView2;
        if (IsActive || core is null || DateTime.UtcNow - InactiveSince < delay) return;
        if (core.IsSuspended || core.IsDocumentPlayingAudio) return;

        // Suspender una página con un vídeo empezado puede obligar a recargarla.
        if (await core.ExecuteScriptAsync(HasStartedMedia) == "true") return;
        if (IsActive || IsClosed) return;

        View.Visible = false; // WebView2 solo permite suspender vistas ocultas.
        if (!await core.TrySuspendAsync() || IsClosed) return;

        // El usuario pudo volver a la pestaña mientras se suspendía.
        if (IsActive)
        {
            Wake();
            return;
        }

        core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
        IsSuspended = true;
        Changed?.Invoke();
    }

    private void Wake()
    {
        if (View.CoreWebView2 is { } core)
        {
            if (core.IsSuspended) core.Resume();
            core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
        }

        IsSuspended = false;
        Changed?.Invoke();
    }

    public void Dispose()
    {
        IsClosed = true;
        Icon?.Dispose();
        Icon = null;
        View.Dispose();
    }
}
