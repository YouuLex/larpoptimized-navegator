using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace LarpOptimized;

// Lo que muestra la página de inicio. El clima es null hasta que se ha elegido una ciudad.
// Key identifica a la página propia: solo se atienden los cambios que la traen.
internal sealed record HomeView(
    Theme Theme, string Engine, long Blocked,
    IReadOnlyList<Entry> Favorites, IReadOnlyList<Entry> History, Func<string, string?> Icon,
    string BackgroundName, string? Background, bool HasPhoto,
    IReadOnlyList<HomeWidget> Widgets, bool Editing, string? Selected,
    bool TwelveHours, WeatherNow? Weather, string? City, bool Fahrenheit, Color OwnColor,
    DateTime Today, string Version, string Key);

// Página de inicio: HTML generado en el equipo, sin cargar nada de internet.
internal static partial class HomePage
{
    // Esta dirección no existe; el navegador la intercepta.
    public const string SearchPrefix = "https://larpoptimized.invalid/buscar?q=";

    private const int MaxLinks = 8;
    private static readonly string[] Avatars =
        ["#ea580c", "#2563eb", "#16a34a", "#9333ea", "#db2777", "#0891b2", "#ca8a04", "#dc2626"];

    private static readonly string[] Months =
    [
        "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio",
        "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre",
    ];

    // La política solo admite este script exacto; el navegador lo lee con finales de línea sencillos.
    private static readonly string Script = Scripts.Home.Replace("\r\n", "\n");

    private static readonly string Policy =
        "default-src 'none'; style-src 'unsafe-inline'; img-src data:; form-action https://larpoptimized.invalid; "
        + $"script-src 'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Script)))}'";

    public static string Build(HomeView view)
    {
        var favorites = view.Widgets.Any(w => w.Kind == "favoritos")
            ? view.Favorites.Take(MaxLinks).ToList()
            : [];
        var contents = view.Widgets.ToDictionary(w => w.Id, w => Content(view, w, favorites));
        var widgets = view.Editing
            ? view.Widgets
            : HomeLayout.Compact(view.Widgets, w => contents[w.Id].Length > 0);

        var html = new StringBuilder();
        html.Append($"""
            <!doctype html>
            <html lang="es" data-v="{view.Version}" style="{Variables(view.Theme)}">
            <meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="{Policy}">
            <meta name="larp" content="{view.Key}">
            <title>Nueva pestaña</title>
            <style>
            """);
        html.Append(Style);
        if (view.Background is { } background)
        {
            html.Append($$"""

                body.fondo { background:linear-gradient(#0002,#0005),{{background}}; background-attachment:fixed; }
                """);
        }

        var classes = $"{(view.Background is null ? "" : "fondo")} {(view.Editing ? "editando" : "")}".Trim();
        var selected = view.Selected is { } id ? $" data-sel=\"{Encode(id)}\"" : "";
        html.Append($"""</style><body class="{classes}"{selected}><main><div class="rejilla">""");
        foreach (var widget in widgets.OrderBy(w => w.Y).ThenBy(w => w.X))
        {
            AppendWidget(html, widget, contents[widget.Id], view.Editing);
        }

        html.Append("</div>");
        AppendFooter(html, view);
        html.Append("</main>");

        if (view.Editing) AppendPanel(html, view);
        else html.Append("""<button type="button" class="flotante" data-op="organizar">✎ Personalizar</button>""");

        html.Append($"<script>{Script}</script></body></html>");
        return html.ToString();
    }

    private static void AppendWidget(StringBuilder html, HomeWidget widget, string content, bool editing)
    {
        var kind = HomeLayout.Kind(widget.Kind)!;
        html.Append($"""<section class="w" data-id="{widget.Id}" data-tipo="{widget.Kind}" data-forma="{widget.Shape}" data-relleno="{widget.Fill}" data-minw="{kind.MinW}" data-minh="{kind.MinH}" style="--x:{widget.X};--y:{widget.Y};--w:{widget.W};--h:{widget.H}">""");

        // Los que no tienen nada que enseñar solo aparecen al personalizar, para poder colocarlos.
        html.Append("""<div class="c">""")
            .Append(content.Length > 0 ? content : $"""<span class="vacio">{kind.Name}: todavía sin contenido</span>""")
            .Append("</div>");

        if (editing)
        {
            html.Append($"""<button type="button" class="x" data-op="quitar" title="Quitar" aria-label="Quitar: {kind.Name}">✕</button><div class="estirar" title="Arrastra para cambiar el tamaño"></div>""");
        }

        html.Append("</section>");
    }

    private static void AppendFooter(StringBuilder html, HomeView view)
    {
        var notes = new List<string>();
        if (view.Blocked > 0 && view.Widgets.All(w => w.Kind != "bloqueados"))
        {
            notes.Add($"<strong>{view.Blocked:N0}</strong> anuncios y rastreadores bloqueados");
        }

        // La licencia de los datos del clima pide nombrar la fuente.
        if (view.Weather is not null && view.Widgets.Any(w => w.Kind == "clima"))
        {
            notes.Add("""Clima: <a href="https://open-meteo.com/">Open-Meteo.com</a>""");
        }

        if (notes.Count > 0) html.Append($"<footer>{string.Join(" · ", notes)}</footer>");
    }

    // El interior de un widget; vacío si todavía no tiene nada que enseñar.
    private static string Content(HomeView view, HomeWidget widget, List<Entry> favorites)
    {
        switch (widget.Kind)
        {
            case "logo":
                return """
                    <div class="marca">
                      <svg viewBox="0 0 256 256" aria-hidden="true">
                        <rect class="m-caja" width="256" height="256" rx="56"/>
                        <path class="m-letra" d="M84 52v152h112" fill="none" stroke-width="36" stroke-linecap="round" stroke-linejoin="round"/>
                        <path class="m-flecha" d="M134 154 188 100M146 90h52v52" fill="none" stroke-width="20" stroke-linecap="round" stroke-linejoin="round"/>
                      </svg>
                      <h1>LarpOptimized</h1>
                    </div>
                    """;

            case "buscador":
                return $"""
                    <form action="https://larpoptimized.invalid/buscar" method="get">
                      <input name="q" placeholder="Busca con {Encode(view.Engine)} o escribe una dirección" autocomplete="off" required>
                    </form>
                    """;

            case "reloj":
                var twelve = view.TwelveHours ? "si" : "no";
                return $"""<strong class="cifra" id="hora" data-doce="{twelve}">&nbsp;</strong><span class="detalle secundario" id="fecha">&nbsp;</span>""";

            case "clima" when view.Weather is { } weather:
                return $"""<strong class="cifra"><i id="clima-icono">{Encode(weather.Icon)}</i> <i id="clima-grados">{Encode(weather.Degrees)}</i></strong><span class="detalle secundario" id="clima-detalle">{Encode(weather.Detail)}</span>""";

            case "calendario":
                return Calendar(view.Today);

            case "nota":
                // El salto inicial lo descarta el navegador: así no se come el primero de la nota.
                return $"""<textarea data-nota="{widget.Id}" maxlength="{HomeLayout.MaxNote}" placeholder="Escribe una nota…" aria-label="Texto de la nota" spellcheck="false">"""
                    + "\n" + Encode(widget.Text) + "</textarea>";

            case "bloqueados":
                return $"""<strong class="cifra">{view.Blocked:N0}</strong><span class="detalle secundario">anuncios y rastreadores bloqueados</span>""";

            // La foto llega aparte (MainForm.Home.cs): dentro de la página no cabrían varias.
            case "imagen" when widget.Image.Length > 0:
                return $"""<img data-foto="{widget.Image}" alt="">""";

            case "enlace" when widget.Url.Length > 0:
                var name = widget.Text.Length > 0 ? widget.Text : Host(widget.Url);
                return $"""<a class="acceso" href="{Encode(widget.Url)}" title="{Encode(widget.Url)}">{Mark(widget.Url, name, view.Icon)}<span>{Encode(name)}</span></a>""";

            case "favoritos":
                return Links("Favoritos", favorites, view.Icon);

            case "recientes":
                // Una entrada por sitio, sin buscadores ni favoritos repetidos.
                var recent = view.History.Reverse()
                    .Where(e => !IsSearchSite(Host(e.Url)) && favorites.All(f => Host(f.Url) != Host(e.Url)))
                    .DistinctBy(e => Host(e.Url))
                    .Take(MaxLinks)
                    .ToList();
                return Links("Recientes", recent, view.Icon);

            default:
                return "";
        }
    }

    private static string Calendar(DateTime today)
    {
        var html = new StringBuilder();
        html.Append($"""<div class="mes">{Months[today.Month - 1]} {today.Year}</div><div class="dias">""");
        foreach (var day in "LMXJVSD") html.Append($"<b>{day}</b>");

        // La semana empieza el lunes.
        var blanks = ((int)new DateTime(today.Year, today.Month, 1).DayOfWeek + 6) % 7;
        for (var i = 0; i < blanks; i++) html.Append("<i></i>");
        for (var day = 1; day <= DateTime.DaysInMonth(today.Year, today.Month); day++)
        {
            html.Append(day == today.Day ? $"""<i class="hoy">{day}</i>""" : $"<i>{day}</i>");
        }

        return html.Append("</div>").ToString();
    }

    // Variables CSS del tema, para poder cambiarlas sin recargar la página.
    public static string Variables(Theme theme) =>
        $"--top:{Hex(theme.Toolbar)};--bottom:{Hex(theme.Strip)};--field:{Hex(theme.Field)};"
        + $"--text:{Hex(theme.Text)};--muted:{Hex(theme.Muted)};"
        + $"--logo:{Hex(theme.Logo)};--mark:{Hex(theme.Mark)};--arrow:{Hex(theme.Arrow)};"
        + $"color-scheme:{(theme.Dark ? "dark" : "light")}";

    private static string Hex(Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";

    // Todo lo que viene de las webs o de lo que se escribe pasa por aquí.
    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    public static string Host(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return url;

        return uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
    }

    private static bool IsSearchSite(string host) =>
        host is "google.com" or "bing.com" or "search.brave.com" or "duckduckgo.com" or "translate.google.com"
        || host.EndsWith(".translate.goog", StringComparison.OrdinalIgnoreCase);

    // El logo del sitio si se tiene; si no, su inicial.
    private static string Mark(string url, string name, Func<string, string?> icon)
    {
        if (icon(url) is { } image) return $"""<b class="logo"><img src="{image}" alt=""></b>""";

        var letter = name.Length > 0 ? name[..1].ToUpperInvariant() : "•";
        return $"""<b style="background:{Avatars[name.Sum(c => c) % Avatars.Length]}">{Encode(letter)}</b>""";
    }

    private static string Links(string heading, List<Entry> entries, Func<string, string?> icon)
    {
        if (entries.Count == 0) return "";

        var html = new StringBuilder($"""<div class="sitios"><h2>{heading}</h2><nav>""");
        foreach (var entry in entries)
        {
            var host = Host(entry.Url);
            var name = host.Length > 0 ? host : entry.Title;
            html.Append($"""<a href="{Encode(entry.Url)}" title="{Encode(entry.Title)}">{Mark(entry.Url, name, icon)}{Encode(name)}</a>""");
        }

        return html.Append("</nav></div>").ToString();
    }
}
