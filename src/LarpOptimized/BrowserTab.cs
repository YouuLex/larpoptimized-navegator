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
    public bool IsLoading { get; private set; }
    public bool IsPlayingAudio { get; private set; }
    public bool IsMuted { get; private set; }
    public bool IsClosed { get; private set; }
    public bool IsHome { get; set; }
    public bool BadCertificate { get; set; } // La página cargó aunque su certificado no es válido.
    public object? CertificateEvents { get; set; } // Se guarda para que siga avisando.
    public bool EditingHome { get; set; } // Personalizando la página de inicio.
    public bool OrganizeNext { get; set; } // Entrar a personalizar cuando termine de cargar.
    public string? SelectWidget { get; set; } // Widget recién añadido: debe salir elegido al repintar.
    public string PageHost { get; set; } = "";
    public string? PendingUrl { get; set; }

    // Dirección actual, sin preguntar al motor; y la que falta por cargar en una pestaña recuperada.
    public string Url { get; set; } = "";
    public string? DeferredUrl { get; set; }
    public int Blocked { get; set; }

    // Código contra anuncios de vídeo puesto en esta pestaña, y traducción en curso.
    public string? VideoScript { get; set; }
    public PageTranslation? Translation { get; set; }

    // Contraseña recién escrita que todavía no se ha decidido guardar.
    public Login? Offer { get; set; }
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

    public void SetLoading(bool loading)
    {
        IsLoading = loading;
        Changed?.Invoke();
    }

    public void SetAudio(bool playing, bool muted)
    {
        IsPlayingAudio = playing;
        IsMuted = muted;
        Changed?.Invoke();
    }

    public void ToggleMute()
    {
        if (View.CoreWebView2 is { } core) core.IsMuted = !core.IsMuted;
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
        View.Visible = false; // WebView2 solo permite suspender vistas ocultas.
    }

    public async Task SuspendIfIdleAsync(TimeSpan delay)
    {
        var core = View.CoreWebView2;
        if (IsActive || core is null || DateTime.UtcNow - InactiveSince < delay) return;
        if (core.IsSuspended || core.IsDocumentPlayingAudio) return;

        // Suspender una página con un vídeo empezado puede obligar a recargarla.
        if (await core.ExecuteScriptAsync(HasStartedMedia) == "true") return;
        if (IsActive || IsClosed) return;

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
