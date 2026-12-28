using System.Net;
using System.Text;

namespace LarpOptimized;

// Página de inicio: HTML fijo, sin scripts, imágenes externas ni conexiones.
internal static class HomePage
{
    // El formulario apunta a una dirección que no existe; el navegador la intercepta.
    public const string SearchPrefix = "https://larpoptimized.invalid/buscar?q=";

    private const int MaxLinks = 8;
    private static readonly string[] Avatars =
        ["#ea580c", "#2563eb", "#16a34a", "#9333ea", "#db2777", "#0891b2", "#ca8a04", "#dc2626"];

    public static string Build(
        Theme theme, string engine, long blocked, IReadOnlyList<Entry> favorites, IReadOnlyList<Entry> history)
    {
        var html = new StringBuilder();
        html.Append($$"""
            <!doctype html>
            <html lang="es" style="{{Variables(theme)}}">
            <meta charset="utf-8">
            <title>Nueva pestaña</title>
            <style>
              body { margin:0; min-height:100vh; font-family:'Segoe UI',sans-serif; color:var(--text);
                     background:linear-gradient(180deg,var(--top) 40%,var(--bottom)) fixed; }
              main { max-width:780px; margin:0 auto; padding:11vh 20px 60px; text-align:center; }
              h1 { font-size:28px; font-weight:600; letter-spacing:-.4px; margin:14px 0 28px; }
              input { width:100%; max-width:580px; box-sizing:border-box; padding:15px 24px; font:15px 'Segoe UI';
                      border:1px solid color-mix(in srgb,var(--muted) 30%,transparent); border-radius:28px;
                      outline:none; background:var(--field); color:var(--text); box-shadow:0 2px 14px #0000001f; }
              input:focus { border-color:var(--logo); box-shadow:0 0 0 3px color-mix(in srgb,var(--logo) 30%,transparent); }
              h2 { font-size:11px; font-weight:600; letter-spacing:1.2px; text-transform:uppercase;
                   color:var(--muted); margin:40px 0 12px; }
              nav { display:flex; flex-wrap:wrap; justify-content:center; gap:8px; }
              a { width:88px; padding:12px 3px 10px; border-radius:14px; text-decoration:none; color:var(--text);
                  font-size:12px; overflow:hidden; white-space:nowrap; text-overflow:ellipsis; }
              a:hover { background:var(--field); }
              b { display:block; width:44px; height:44px; margin:0 auto 9px; line-height:44px;
                  border-radius:50%; color:#fff; font-size:18px; font-weight:600; }
              footer { margin-top:48px; font-size:12px; color:var(--muted); }
              footer strong { color:var(--text); }
            </style>
            <main>
              <svg width="68" height="68" viewBox="0 0 256 256" aria-hidden="true">
                <rect width="256" height="256" rx="56" style="fill:var(--logo)"/>
                <path d="M84 52v152h112" fill="none" style="stroke:var(--mark)" stroke-width="36" stroke-linecap="round" stroke-linejoin="round"/>
                <path d="M134 154 188 100M146 90h52v52" fill="none" style="stroke:var(--arrow)" stroke-width="20" stroke-linecap="round" stroke-linejoin="round"/>
              </svg>
              <h1>LarpOptimized</h1>
              <form action="https://larpoptimized.invalid/buscar" method="get">
                <input name="q" placeholder="Busca con {{WebUtility.HtmlEncode(engine)}} o escribe una dirección" autocomplete="off" required>
              </form>
            """);

        var saved = favorites.Take(MaxLinks).ToList();
        AppendLinks(html, "Favoritos", saved);

        // Recientes: una entrada por sitio, sin buscadores ni favoritos repetidos.
        var recent = history.Reverse()
            .Where(e => !IsSearchSite(Host(e.Url)) && saved.All(f => Host(f.Url) != Host(e.Url)))
            .DistinctBy(e => Host(e.Url))
            .Take(MaxLinks)
            .ToList();
        AppendLinks(html, "Recientes", recent);

        if (blocked > 0)
        {
            html.Append($"<footer><strong>{blocked:N0}</strong> anuncios y rastreadores bloqueados</footer>");
        }

        return html.Append("</main></html>").ToString();
    }

    // Variables CSS del tema, para poder cambiarlas sin recargar la página.
    public static string Variables(Theme theme) =>
        $"--top:{Hex(theme.Toolbar)};--bottom:{Hex(theme.Strip)};--field:{Hex(theme.Field)};"
        + $"--text:{Hex(theme.Text)};--muted:{Hex(theme.Muted)};"
        + $"--logo:{Hex(theme.Logo)};--mark:{Hex(theme.Mark)};--arrow:{Hex(theme.Arrow)}";

    private static string Hex(Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";

    private static string Host(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return url;

        return uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
    }

    private static bool IsSearchSite(string host) =>
        host is "google.com" or "bing.com" or "search.brave.com" or "duckduckgo.com" or "translate.google.com"
        || host.EndsWith(".translate.goog", StringComparison.OrdinalIgnoreCase);

    private static void AppendLinks(StringBuilder html, string heading, List<Entry> entries)
    {
        if (entries.Count == 0) return;

        html.Append($"<h2>{heading}</h2><nav>");
        foreach (var entry in entries)
        {
            var host = Host(entry.Url);
            var name = host.Length > 0 ? host : entry.Title;
            var letter = name.Length > 0 ? name[..1].ToUpperInvariant() : "•";
            var color = Avatars[name.Sum(c => c) % Avatars.Length];

            // Todo lo que viene de las webs se escapa.
            html.Append($"""<a href="{WebUtility.HtmlEncode(entry.Url)}" title="{WebUtility.HtmlEncode(entry.Title)}"><b style="background:{color}">{WebUtility.HtmlEncode(letter)}</b>{WebUtility.HtmlEncode(name)}</a>""");
        }

        html.Append("</nav>");
    }
}
