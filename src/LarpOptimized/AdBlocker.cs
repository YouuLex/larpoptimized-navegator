using System.Net;

namespace LarpOptimized;

// Lista corta de redes de publicidad y rastreo. Solo las peticiones a estos dominios
// pasan por el programa, así que el resto de la navegación no se ralentiza por ello.
internal static class AdBlocker
{
    public static readonly string[] Domains =
    [
        "doubleclick.net", "googlesyndication.com", "googleadservices.com", "google-analytics.com",
        "googletagservices.com", "adservice.google.com", "2mdn.net", "amazon-adsystem.com",
        "adnxs.com", "adsrvr.org", "adform.net", "advertising.com", "criteo.com", "criteo.net",
        "taboola.com", "outbrain.com", "pubmatic.com", "rubiconproject.com", "openx.net",
        "casalemedia.com", "smartadserver.com", "sharethrough.com", "teads.tv", "moatads.com",
        "scorecardresearch.com", "quantserve.com", "hotjar.com", "mgid.com", "revcontent.com",
        "popads.net", "popcash.net", "propellerads.com", "adsterra.com", "exoclick.com",
        "trafficjunky.net", "juicyads.com", "serving-sys.com", "yieldmo.com", "bidswitch.net",
        "indexww.com", "lijit.com", "media.net", "zedo.com", "adroll.com", "ads-twitter.com",
        "ads.linkedin.com", "bat.bing.com", "mathtag.com", "rlcdn.com", "demdex.net",
        "everesttech.net", "krxd.net", "bluekai.com", "agkn.com", "chartbeat.net",
    ];

    private static readonly HashSet<string> Blocked = new(Domains, StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> SecondLevel =
        new(["com", "net", "org", "edu", "gov", "gob", "co", "ac", "mil"], StringComparer.OrdinalIgnoreCase);

    // Oculta los huecos de anuncios que quedan en la página (incluidos los de la portada de YouTube).
    public const string HideScript = """
        (() => {
          const style = document.createElement('style');
          style.textContent = 'ins.adsbygoogle,[id^="google_ads_iframe"],[id^="div-gpt-ad"],ytd-ad-slot-renderer,'
            + 'ytd-display-ad-renderer,ytd-promoted-sparkles-web-renderer,#masthead-ad,#player-ads,'
            + 'ytd-in-feed-ad-layout-renderer,ytd-banner-promo-renderer,.ytp-ad-overlay-container,'
            + 'ytd-rich-item-renderer:has(ytd-ad-slot-renderer),'
            + 'ytd-engagement-panel-section-list-renderer[target-id="engagement-panel-ads"]{display:none!important}';
          document.documentElement.appendChild(style);
        })()
        """;

    public static bool IsAdHost(string host)
    {
        while (true)
        {
            if (Blocked.Contains(host)) return true;

            var dot = host.IndexOf('.');
            if (dot < 0) return false;

            host = host[(dot + 1)..];
        }
    }

    // Aproximación suficiente del "sitio": las dos últimas partes del dominio,
    // o tres en casos como "ejemplo.com.co", para que una excepción no abarque todo ".com.co".
    public static string Site(string host)
    {
        var parts = host.Split('.');
        if (parts.Length <= 2 || IPAddress.TryParse(host, out _)) return host;

        var take = parts[^1].Length == 2 && SecondLevel.Contains(parts[^2]) ? 3 : 2;
        return string.Join('.', parts[^take..]);
    }

    public static bool ShouldBlock(string requestUrl, string pageHost) =>
        Uri.TryCreate(requestUrl, UriKind.Absolute, out var uri)
        && IsAdHost(uri.Host)
        // Si se entró a propósito en ese sitio, no se bloquea su propio contenido.
        && !Site(uri.Host).Equals(Site(pageHost), StringComparison.OrdinalIgnoreCase);
}
