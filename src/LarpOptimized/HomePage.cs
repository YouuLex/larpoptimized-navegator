using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace LarpOptimized;

// Lo que muestra la página de inicio. El clima es null hasta que se ha elegido una ciudad.
internal sealed record HomeView(
    Theme Theme, string Engine, long Blocked,
    IReadOnlyList<Entry> Favorites, IReadOnlyList<Entry> History,
    Func<string, string?> Icon, string? Background,
    IReadOnlyList<HomeBlock> Blocks, bool Editing, string Note,
    bool TwelveHours, WeatherNow? Weather, DateTime Today, string Version);

// Página de inicio: HTML generado en el equipo, sin cargar nada de internet.
internal static class HomePage
{
    // Estas direcciones no existen; el navegador las intercepta.
    public const string SearchPrefix = "https://larpoptimized.invalid/buscar?q=";
    public const string CustomizeUrl = "https://larpoptimized.invalid/personalizar";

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
              main { max-width:780px; margin:0 auto; padding:2vh 20px 60px; text-align:center; }
              main.sin-widgets { padding-top:9vh; }
              .rejilla { display:flex; flex-wrap:wrap; justify-content:center; gap:12px; }
              .bloque { box-sizing:border-box; min-width:0; display:flex; flex-direction:column; }
              .t1 { width:calc(25% - 9px); } .t2 { width:calc(50% - 6px); } .t4 { width:100%; }
              .contenido { flex:1; min-width:0; display:flex; flex-direction:column; justify-content:center; }
              .tarjeta { padding:8px 14px; border-radius:18px; background:var(--field); box-shadow:0 2px 14px #0000001f; }
              .tarjeta strong { font-size:32px; font-weight:300; line-height:1.25; }
              .t1 .tarjeta strong { font-size:26px; white-space:nowrap; }
              .tarjeta i { font-style:normal; }
              .tarjeta span { font-size:12px; color:var(--muted); }
              .marca { display:flex; flex-direction:column; align-items:center; gap:4px; }
              .marca svg { width:60px; height:60px; }
              .t2 .marca { flex-direction:row; justify-content:center; gap:12px; }
              .t2 .marca svg { width:44px; height:44px; }
              h1 { font-size:24px; font-weight:600; letter-spacing:-.4px; margin:4px 0; }
              main.sin-widgets .marca svg { width:68px; height:68px; }
              main.sin-widgets h1 { font-size:28px; margin:8px 0 12px; }
              form { margin:0; }
              input { width:100%; max-width:580px; box-sizing:border-box; padding:14px 24px; font:15px 'Segoe UI';
                      border:1px solid color-mix(in srgb,var(--muted) 30%,transparent); border-radius:28px;
                      outline:none; background:var(--field); color:var(--text); box-shadow:0 2px 14px #0000001f; }
              input:focus { border-color:var(--logo); box-shadow:0 0 0 3px color-mix(in srgb,var(--logo) 30%,transparent); }
              h2 { font-size:11px; font-weight:600; letter-spacing:1.2px; text-transform:uppercase;
                   color:var(--muted); margin:6px 0; }
              nav { display:flex; flex-wrap:wrap; justify-content:center; gap:6px; }
              nav a { width:84px; padding:8px 3px 6px; border-radius:14px; text-decoration:none; color:var(--text);
                      font-size:12px; overflow:hidden; white-space:nowrap; text-overflow:ellipsis; }
              nav a:hover { background:var(--field); }
              nav b { display:flex; align-items:center; justify-content:center; width:44px; height:44px;
                      margin:0 auto 7px; border-radius:50%; color:#fff; font-size:18px; font-weight:600; }
              nav b.logo { background:#fff; box-shadow:0 1px 6px #0000002e; }
              nav img { width:26px; height:26px; object-fit:contain; }
              .mes { font-size:13px; font-weight:600; margin-bottom:4px; }
              .dias { display:grid; grid-template-columns:repeat(7,1fr); max-width:260px; width:100%; margin:0 auto;
                      font-size:11px; line-height:17px; }
              .dias b { font-weight:600; color:var(--muted); }
              .dias i { font-style:normal; }
              .dias i.hoy { border-radius:9px; background:var(--logo); color:var(--mark); font-weight:600; }
              textarea { box-sizing:border-box; width:100%; height:100%; min-height:72px; resize:none; border:0;
                         outline:none; background:transparent; color:inherit; font:13px/1.4 'Segoe UI'; }
              .vacio { font-size:12px; color:var(--muted); padding:8px; }
              footer { margin-top:18px; font-size:12px; color:var(--muted); }
              footer strong { color:var(--text); }
              footer a { color:inherit; }
              @media (max-width:640px) { .t1 { width:calc(50% - 6px); } .t2 { width:100%; } }
              .flotantes { position:fixed; right:16px; bottom:14px; display:flex; gap:8px; }
              .flotante { padding:8px 14px; border:0; border-radius:18px; font:12px 'Segoe UI'; cursor:pointer;
                          text-decoration:none; color:var(--muted); background:var(--field);
                          box-shadow:0 1px 8px #0000002e; }
              .flotante:hover { color:var(--text); }
              .bandeja { display:flex; flex-wrap:wrap; justify-content:center; align-items:center; gap:6px;
                         margin-bottom:12px; padding:10px; border-radius:16px; background:var(--field);
                         color:var(--text); font-size:12px; }
              .bandeja p { width:100%; margin:0 0 2px; color:var(--muted); }
              .bandeja button, .barra button { border:0; cursor:pointer; font:12px 'Segoe UI'; color:var(--text);
                         background:color-mix(in srgb,var(--muted) 18%,var(--field)); border-radius:10px; }
              .bandeja button { padding:5px 10px; }
              .bandeja button.listo { background:var(--logo); color:var(--mark); font-weight:600; }
              .editando .bloque { padding:5px; border:2px dashed color-mix(in srgb,var(--logo) 70%,transparent);
                         border-radius:20px; cursor:grab; touch-action:none; user-select:none; }
              .editando .contenido { pointer-events:none; }
              .barra { display:flex; justify-content:center; gap:4px; margin-bottom:4px; }
              .barra button { min-width:28px; padding:2px 6px; }
              .bloque.arrastrado { opacity:.55; cursor:grabbing; }
              body.fondo h1, body.fondo h2, body.fondo .vacio, body.fondo footer, body.fondo footer strong
                  { color:#fff; text-shadow:0 1px 4px #000c; }
              body.fondo nav a { color:#fff; background:#0007; }
              body.fondo nav a:hover { background:#000a; }
              body.fondo .tarjeta, body.fondo .flotante { color:#fff; background:#0009; }
              body.fondo .tarjeta span, body.fondo .dias b { color:#e5e7eb; }
            """);

        if (view.Background is { } background)
        {
            html.Append($$"""
                  body.fondo { background:linear-gradient(#0002,#0005),{{background}}; background-attachment:fixed; }
                """);
        }

        var classes = (view.Background is null ? "" : "fondo") + (view.Editing ? " editando" : "");
        var widgets = view.Blocks.Any(b => b.Id is "reloj" or "clima" or "calendario" or "nota" or "bloqueados");
        html.Append($$"""
            </style>
            <body class="{{classes.Trim()}}">
            <main class="{{(widgets || view.Editing ? "" : "sin-widgets")}}">
            """);

        if (view.Editing) AppendTray(html, view);

        var favorites = view.Blocks.Any(b => b.Id == "favoritos")
            ? view.Favorites.Take(MaxLinks).ToList()
            : [];

        html.Append("""<div class="rejilla">""");
        foreach (var block in view.Blocks)
        {
            var content = new StringBuilder();
            var card = AppendBlock(content, block.Id, view, favorites);

            // Los que no tienen nada que enseñar solo aparecen al organizar, para poder colocarlos.
            if (content.Length == 0)
            {
                if (!view.Editing) continue;

                content.Append($"""<span class="vacio">{HomeLayout.Kind(block.Id)?.Name}: todavía sin contenido</span>""");
            }

            html.Append($"""<section class="bloque t{block.Size}" data-id="{block.Id}">""");
            if (view.Editing) AppendControls(html, block);
            html.Append($"""<div class="contenido{(card ? " tarjeta" : "")}">""").Append(content).Append("</div></section>");
        }

        html.Append("</div>");

        var notes = new List<string>();
        if (view.Blocked > 0 && view.Blocks.All(b => b.Id != "bloqueados"))
        {
            notes.Add($"<strong>{view.Blocked:N0}</strong> anuncios y rastreadores bloqueados");
        }

        // La licencia de los datos del clima pide nombrar la fuente.
        if (view.Weather is not null && view.Blocks.Any(b => b.Id == "clima"))
        {
            notes.Add("""Clima: <a href="https://open-meteo.com/">Open-Meteo.com</a>""");
        }

        if (notes.Count > 0) html.Append($"<footer>{string.Join(" · ", notes)}</footer>");

        var organize = view.Editing ? "✓ Listo" : "✎ Organizar";
        html.Append($"""
            </main>
            <div class="flotantes"><button class="flotante" type="button" data-op="organizar">{organize}</button><a class="flotante" href="{CustomizeUrl}">⚙ Personalizar</a></div>
            <script>{Script}</script></body></html>
            """);

        return html.ToString();
    }

    // Escribe el contenido de un bloque y dice si va dentro de una tarjeta.
    private static bool AppendBlock(StringBuilder html, string id, HomeView view, List<Entry> favorites)
    {
        switch (id)
        {
            case "logo":
                html.Append("""
                    <div class="marca">
                      <svg viewBox="0 0 256 256" aria-hidden="true">
                        <rect width="256" height="256" rx="56" style="fill:var(--logo)"/>
                        <path d="M84 52v152h112" fill="none" style="stroke:var(--mark)" stroke-width="36" stroke-linecap="round" stroke-linejoin="round"/>
                        <path d="M134 154 188 100M146 90h52v52" fill="none" style="stroke:var(--arrow)" stroke-width="20" stroke-linecap="round" stroke-linejoin="round"/>
                      </svg>
                      <h1>LarpOptimized</h1>
                    </div>
                    """);
                return false;

            case "buscador":
                html.Append($"""
                    <form action="https://larpoptimized.invalid/buscar" method="get">
                      <input name="q" placeholder="Busca con {WebUtility.HtmlEncode(view.Engine)} o escribe una dirección" autocomplete="off" required>
                    </form>
                    """);
                return false;

            case "reloj":
                var twelve = view.TwelveHours ? "si" : "no";
                html.Append($"""<strong id="hora" data-doce="{twelve}">&nbsp;</strong><span id="fecha">&nbsp;</span>""");
                return true;

            case "clima" when view.Weather is { } weather:
                html.Append($"""<strong><i id="clima-icono">{WebUtility.HtmlEncode(weather.Icon)}</i> <i id="clima-grados">{WebUtility.HtmlEncode(weather.Degrees)}</i></strong><span id="clima-detalle">{WebUtility.HtmlEncode(weather.Detail)}</span>""");
                return true;

            case "calendario":
                AppendCalendar(html, view.Today);
                return true;

            case "nota":
                // El salto inicial lo descarta el navegador: así no se come el primero de la nota.
                html.Append($"""<textarea id="nota" maxlength="{HomeLayout.MaxNote}" placeholder="Escribe una nota…" aria-label="Texto de la nota" spellcheck="false">""")
                    .Append('\n').Append(WebUtility.HtmlEncode(view.Note)).Append("</textarea>");
                return true;

            case "bloqueados":
                html.Append($"<strong>{view.Blocked:N0}</strong><span>anuncios y rastreadores bloqueados</span>");
                return true;

            case "favoritos":
                AppendLinks(html, "Favoritos", favorites, view.Icon);
                return false;

            case "recientes":
                // Una entrada por sitio, sin buscadores ni favoritos repetidos.
                var recent = view.History.Reverse()
                    .Where(e => !IsSearchSite(Host(e.Url)) && favorites.All(f => Host(f.Url) != Host(e.Url)))
                    .DistinctBy(e => Host(e.Url))
                    .Take(MaxLinks)
                    .ToList();
                AppendLinks(html, "Recientes", recent, view.Icon);
                return false;

            default:
                return false;
        }
    }

    private static void AppendCalendar(StringBuilder html, DateTime today)
    {
        html.Append($"""<div class="mes">{Months[today.Month - 1]} {today.Year}</div><div class="dias">""");
        foreach (var day in "LMXJVSD") html.Append($"<b>{day}</b>");

        // La semana empieza el lunes.
        var blanks = ((int)new DateTime(today.Year, today.Month, 1).DayOfWeek + 6) % 7;
        for (var i = 0; i < blanks; i++) html.Append("<i></i>");
        for (var day = 1; day <= DateTime.DaysInMonth(today.Year, today.Month); day++)
        {
            html.Append(day == today.Day ? $"""<i class="hoy">{day}</i>""" : $"<i>{day}</i>");
        }

        html.Append("</div>");
    }

    // Arriba, al organizar: lo que se puede añadir y cómo terminar.
    private static void AppendTray(StringBuilder html, HomeView view)
    {
        html.Append("""<div class="bandeja"><p>Arrastra los bloques para moverlos. Con ⇔ cambias el ancho y con ✕ los quitas.</p>""");
        foreach (var kind in HomeLayout.Kinds.Where(k => view.Blocks.All(b => b.Id != k.Id)))
        {
            html.Append($"""<button type="button" data-op="poner" data-id="{kind.Id}">+ {kind.Name}</button>""");
        }

        html.Append("""<button type="button" data-op="restablecer">Restablecer</button>""");
        html.Append("""<button type="button" class="listo" data-op="organizar">Listo</button></div>""");
    }

    private static void AppendControls(StringBuilder html, HomeBlock block)
    {
        var name = HomeLayout.Kind(block.Id)?.Name;
        html.Append($"""
            <div class="barra"><button type="button" data-op="mover" data-paso="-1" title="Mover antes" aria-label="Mover antes: {name}">◀</button><button type="button" data-op="mover" data-paso="1" title="Mover después" aria-label="Mover después: {name}">▶</button><button type="button" data-op="tamano" title="Cambiar el ancho" aria-label="Cambiar el ancho: {name}">⇔</button><button type="button" data-op="quitar" title="Quitar" aria-label="Quitar: {name}">✕</button></div>
            """);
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
