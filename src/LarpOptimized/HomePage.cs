using System.Net;
using System.Text;

namespace LarpOptimized;

// Página de inicio: HTML fijo, sin scripts, imágenes externas ni conexiones.
internal static class HomePage
{
    // El formulario apunta a una dirección que no existe; el navegador la intercepta.
    public const string SearchPrefix = "https://larpoptimized.invalid/buscar?q=";

    private const int MaxLinks = 8;

    public static string Build(Theme theme, IReadOnlyList<Entry> favorites, IReadOnlyList<Entry> history)
    {
        var html = new StringBuilder();
        html.Append($$"""
            <!doctype html>
            <html lang="es" style="{{Variables(theme)}}">
            <meta charset="utf-8">
            <title>Nueva pestaña</title>
            <style>
              body { margin:0; min-height:100vh; font-family:'Segoe UI',sans-serif; color:var(--text);
                     background:linear-gradient(160deg,var(--top),var(--bottom)) fixed; }
              main { max-width:760px; margin:0 auto; padding:13vh 20px 40px; text-align:center; }
              h1 { font-size:30px; font-weight:600; margin:12px 0 28px; }
              input { width:100%; max-width:540px; box-sizing:border-box; padding:15px 22px; font:16px 'Segoe UI';
                      border:1px solid transparent; border-radius:30px; outline:none;
                      background:var(--field); color:var(--text); box-shadow:0 4px 18px #0003; }
              input:focus { border-color:var(--logo); }
              h2 { font-size:13px; font-weight:600; color:var(--muted); margin:38px 0 12px; }
              nav { display:flex; flex-wrap:wrap; justify-content:center; gap:6px; }
              a { width:84px; padding:10px 2px; border-radius:12px; text-decoration:none; color:var(--text);
                  font-size:12px; overflow:hidden; white-space:nowrap; text-overflow:ellipsis; }
              a:hover { background:var(--field); }
              b { display:block; width:46px; height:46px; margin:0 auto 8px; line-height:46px;
                  border-radius:14px; background:var(--field); font-size:20px; box-shadow:0 2px 8px #0002; }
            </style>
            <main>
              <svg width="72" height="72" viewBox="0 0 256 256" aria-hidden="true">
                <rect width="256" height="256" rx="56" style="fill:var(--logo)"/>
                <path d="M84 52v152h112" fill="none" style="stroke:var(--mark)" stroke-width="36" stroke-linecap="round" stroke-linejoin="round"/>
                <path d="M134 154 188 100M146 90h52v52" fill="none" style="stroke:var(--arrow)" stroke-width="20" stroke-linecap="round" stroke-linejoin="round"/>
              </svg>
              <h1>LarpOptimized</h1>
              <form action="https://larpoptimized.invalid/buscar" method="get">
                <input name="q" placeholder="Busca o escribe una dirección" autocomplete="off" required>
              </form>
            """);

        var saved = favorites.Take(MaxLinks).ToList();
        AppendLinks(html, "Favoritos", saved);

        // Recientes: una entrada por sitio, sin repetir los favoritos.
        var recent = history.Reverse()
            .Where(e => saved.All(f => Host(f.Url) != Host(e.Url)))
            .DistinctBy(e => Host(e.Url))
            .Take(MaxLinks)
            .ToList();
        AppendLinks(html, "Recientes", recent);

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

    private static void AppendLinks(StringBuilder html, string heading, List<Entry> entries)
    {
        if (entries.Count == 0) return;

        html.Append($"<h2>{heading}</h2><nav>");
        foreach (var entry in entries)
        {
            var host = Host(entry.Url);
            var name = host.Length > 0 ? host : entry.Title;
            var letter = name.Length > 0 ? name[..1].ToUpperInvariant() : "•";

            // Todo lo que viene de las webs se escapa.
            html.Append($"""<a href="{WebUtility.HtmlEncode(entry.Url)}" title="{WebUtility.HtmlEncode(entry.Title)}"><b>{WebUtility.HtmlEncode(letter)}</b>{WebUtility.HtmlEncode(name)}</a>""");
        }

        html.Append("</nav>");
    }
}
