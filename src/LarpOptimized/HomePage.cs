using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace LarpOptimized;

// Lo que muestra la página de inicio. Las listas vacías y el clima null ocultan su sección.
internal sealed record HomeView(
    Theme Theme, string Engine, long Blocked,
    IReadOnlyList<Entry> Favorites, IReadOnlyList<Entry> History,
    Func<string, string?> Icon, string? Background,
    bool Clock, bool TwelveHours, WeatherNow? Weather, int Version);

// Página de inicio: HTML generado en el equipo, sin cargar nada de internet.
internal static class HomePage
{
    // Estas direcciones no existen; el navegador las intercepta.
    public const string SearchPrefix = "https://larpoptimized.invalid/buscar?q=";
    public const string CustomizeUrl = "https://larpoptimized.invalid/personalizar";

    private const int MaxLinks = 8;
    private static readonly string[] Avatars =
        ["#ea580c", "#2563eb", "#16a34a", "#9333ea", "#db2777", "#0891b2", "#ca8a04", "#dc2626"];

    // El único script, para el reloj. En una sola línea: la política de la página solo admite este texto exacto.
    private const string ClockScript =
        "(()=>{const h=document.getElementById('hora'),f=document.getElementById('fecha'),d=h.dataset.doce==='si';"
        + "const t=()=>{const n=new Date();h.textContent=n.toLocaleTimeString('es',{hour:'numeric',minute:'2-digit',hour12:d});"
        + "f.textContent=n.toLocaleDateString('es',{weekday:'long',day:'numeric',month:'long'})};"
        + "clearInterval(window.reloj);t();window.reloj=setInterval(t,5000);document.addEventListener('visibilitychange',t)})()";

    private static readonly string Policy =
        "default-src 'none'; style-src 'unsafe-inline'; img-src data:; form-action https://larpoptimized.invalid; "
        + $"script-src 'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(ClockScript)))}'";

    public static string Build(HomeView view)
    {
        var widgets = view.Clock || view.Weather is not null;
        var html = new StringBuilder();
        html.Append($$"""
            <!doctype html>
            <html lang="es" data-v="{{view.Version}}" style="{{Variables(view.Theme)}}">
            <meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="{{Policy}}">
            <meta name="larp" content="inicio">
            <title>Nueva pestaña</title>
            <style>
              body { margin:0; min-height:100vh; font-family:'Segoe UI',sans-serif; color:var(--text);
                     background:linear-gradient(180deg,var(--top) 40%,var(--bottom)) fixed; }
              main { max-width:780px; margin:0 auto; padding:11vh 20px 16px; text-align:center; }
              main.con-widgets { padding-top:2vh; }
              .widgets { display:flex; flex-wrap:wrap; justify-content:center; gap:12px; margin-bottom:26px; }
              .tarjeta { display:flex; flex-direction:column; justify-content:center; min-width:200px; padding:10px 22px;
                         border-radius:18px; background:var(--field); box-shadow:0 2px 14px #0000001f; }
              .tarjeta strong { font-size:32px; font-weight:300; line-height:1.25; }
              .tarjeta i { font-style:normal; }
              .tarjeta span { font-size:12px; color:var(--muted); }
              h1 { font-size:28px; font-weight:600; letter-spacing:-.4px; margin:14px 0 28px; }
              input { width:100%; max-width:580px; box-sizing:border-box; padding:15px 24px; font:15px 'Segoe UI';
                      border:1px solid color-mix(in srgb,var(--muted) 30%,transparent); border-radius:28px;
                      outline:none; background:var(--field); color:var(--text); box-shadow:0 2px 14px #0000001f; }
              input:focus { border-color:var(--logo); box-shadow:0 0 0 3px color-mix(in srgb,var(--logo) 30%,transparent); }
              h2 { font-size:11px; font-weight:600; letter-spacing:1.2px; text-transform:uppercase;
                   color:var(--muted); margin:36px 0 12px; }
              nav { display:flex; flex-wrap:wrap; justify-content:center; gap:8px; }
              nav a { width:88px; padding:12px 3px 10px; border-radius:14px; text-decoration:none; color:var(--text);
                      font-size:12px; overflow:hidden; white-space:nowrap; text-overflow:ellipsis; }
              nav a:hover { background:var(--field); }
              nav b { display:flex; align-items:center; justify-content:center; width:44px; height:44px;
                      margin:0 auto 9px; border-radius:50%; color:#fff; font-size:18px; font-weight:600; }
              nav b.logo { background:#fff; box-shadow:0 1px 6px #0000002e; }
              nav img { width:26px; height:26px; object-fit:contain; }
              footer { margin-top:40px; font-size:12px; color:var(--muted); }
              footer strong { color:var(--text); }
              footer a { color:inherit; }
              /* Con widgets se aprieta un poco para que quepa en pantallas pequeñas. */
              main.con-widgets .widgets { margin-bottom:14px; }
              main.con-widgets .tarjeta { padding:6px 22px; }
              main.con-widgets .tarjeta strong { font-size:28px; }
              main.con-widgets svg { width:48px; height:48px; }
              main.con-widgets h1 { font-size:22px; margin:6px 0 14px; }
              main.con-widgets h2 { margin:18px 0 6px; }
              main.con-widgets nav a { padding:8px 3px 6px; }
              main.con-widgets footer { margin-top:16px; }
              /* En ventanas estrechas el botón flotante no debe tapar el final. */
              @media (max-width:1000px) { main { padding-bottom:60px; } }
              .personalizar { position:fixed; right:16px; bottom:14px; padding:8px 14px; border-radius:18px;
                              font-size:12px; text-decoration:none; color:var(--muted); background:var(--field);
                              box-shadow:0 1px 8px #0000002e; }
              .personalizar:hover { color:var(--text); }
              body.fondo h1, body.fondo h2, body.fondo footer, body.fondo footer strong
                  { color:#fff; text-shadow:0 1px 4px #000c; }
              body.fondo nav a { color:#fff; background:#0007; }
              body.fondo nav a:hover { background:#000a; }
              body.fondo .tarjeta, body.fondo .personalizar { color:#fff; background:#0009; }
              body.fondo .tarjeta span { color:#e5e7eb; }
            """);

        if (view.Background is { } background)
        {
            html.Append($$"""
                  body.fondo { background:linear-gradient(#0002,#0005),{{background}}; background-attachment:fixed; }
                """);
        }

        html.Append($$"""
            </style>
            <body class="{{(view.Background is null ? "" : "fondo")}}">
            <main class="{{(widgets ? "con-widgets" : "")}}">
            """);

        if (widgets) AppendWidgets(html, view);

        html.Append($$"""
              <svg width="68" height="68" viewBox="0 0 256 256" aria-hidden="true">
                <rect width="256" height="256" rx="56" style="fill:var(--logo)"/>
                <path d="M84 52v152h112" fill="none" style="stroke:var(--mark)" stroke-width="36" stroke-linecap="round" stroke-linejoin="round"/>
                <path d="M134 154 188 100M146 90h52v52" fill="none" style="stroke:var(--arrow)" stroke-width="20" stroke-linecap="round" stroke-linejoin="round"/>
              </svg>
              <h1>LarpOptimized</h1>
              <form action="https://larpoptimized.invalid/buscar" method="get">
                <input name="q" placeholder="Busca con {{WebUtility.HtmlEncode(view.Engine)}} o escribe una dirección" autocomplete="off" required>
              </form>
            """);

        var saved = view.Favorites.Take(MaxLinks).ToList();
        AppendLinks(html, "Favoritos", saved, view.Icon);

        // Recientes: una entrada por sitio, sin buscadores ni favoritos repetidos.
        var recent = view.History.Reverse()
            .Where(e => !IsSearchSite(Host(e.Url)) && saved.All(f => Host(f.Url) != Host(e.Url)))
            .DistinctBy(e => Host(e.Url))
            .Take(MaxLinks)
            .ToList();
        AppendLinks(html, "Recientes", recent, view.Icon);

        var notes = new List<string>();
        if (view.Blocked > 0) notes.Add($"<strong>{view.Blocked:N0}</strong> anuncios y rastreadores bloqueados");

        // La licencia de los datos del clima pide nombrar la fuente.
        if (view.Weather is not null) notes.Add("""Clima: <a href="https://open-meteo.com/">Open-Meteo.com</a>""");
        if (notes.Count > 0) html.Append($"<footer>{string.Join(" · ", notes)}</footer>");

        html.Append($"""</main><a class="personalizar" href="{CustomizeUrl}">⚙ Personalizar</a>""");
        if (view.Clock) html.Append($"<script>{ClockScript}</script>");

        return html.Append("</body></html>").ToString();
    }

    private static void AppendWidgets(StringBuilder html, HomeView view)
    {
        html.Append("""<div class="widgets">""");
        if (view.Clock)
        {
            var twelve = view.TwelveHours ? "si" : "no";
            html.Append($"""<div class="tarjeta"><strong id="hora" data-doce="{twelve}">&nbsp;</strong><span id="fecha">&nbsp;</span></div>""");
        }

        if (view.Weather is { } weather)
        {
            html.Append($"""
                <div class="tarjeta"><strong><i id="clima-icono">{WebUtility.HtmlEncode(weather.Icon)}</i> <i id="clima-grados">{WebUtility.HtmlEncode(weather.Degrees)}</i></strong><span id="clima-detalle">{WebUtility.HtmlEncode(weather.Detail)}</span></div>
                """);
        }

        html.Append("</div>");
    }

    // Variables CSS del tema, para poder cambiarlas sin recargar la página.
    public static string Variables(Theme theme) =>
        $"--top:{Hex(theme.Toolbar)};--bottom:{Hex(theme.Strip)};--field:{Hex(theme.Field)};"
        + $"--text:{Hex(theme.Text)};--muted:{Hex(theme.Muted)};"
        + $"--logo:{Hex(theme.Logo)};--mark:{Hex(theme.Mark)};--arrow:{Hex(theme.Arrow)}";

    private static string Hex(Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";

    public static string Host(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return url;

        return uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
    }

    private static bool IsSearchSite(string host) =>
        host is "google.com" or "bing.com" or "search.brave.com" or "duckduckgo.com" or "translate.google.com"
        || host.EndsWith(".translate.goog", StringComparison.OrdinalIgnoreCase);

    private static void AppendLinks(
        StringBuilder html, string heading, List<Entry> entries, Func<string, string?> icon)
    {
        if (entries.Count == 0) return;

        html.Append($"<h2>{heading}</h2><nav>");
        foreach (var entry in entries)
        {
            var host = Host(entry.Url);
            var name = host.Length > 0 ? host : entry.Title;
            var letter = name.Length > 0 ? name[..1].ToUpperInvariant() : "•";
            var color = Avatars[name.Sum(c => c) % Avatars.Length];

            // El logo del sitio si se tiene; si no, su inicial.
            var mark = icon(entry.Url) is { } image
                ? $"""<b class="logo"><img src="{image}" alt=""></b>"""
                : $"""<b style="background:{color}">{WebUtility.HtmlEncode(letter)}</b>""";

            // Todo lo que viene de las webs se escapa.
            html.Append($"""<a href="{WebUtility.HtmlEncode(entry.Url)}" title="{WebUtility.HtmlEncode(entry.Title)}">{mark}{WebUtility.HtmlEncode(name)}</a>""");
        }

        html.Append("</nav>");
    }
}
