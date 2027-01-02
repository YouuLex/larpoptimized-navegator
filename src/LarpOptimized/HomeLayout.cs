using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace LarpOptimized;

// Bloque de versiones anteriores; solo se lee para pasarlo a la cuadrícula.
internal sealed record HomeBlock(string Id, int Size);

// Un widget de la página de inicio: qué es, dónde está en la cuadrícula y cómo se ve.
internal sealed record HomeWidget
{
    public string Id { get; init; } = "";
    public string Kind { get; init; } = "";
    public int X { get; init; }
    public int Y { get; init; }
    public int W { get; init; }
    public int H { get; init; }
    public string Shape { get; init; } = "";
    public string Fill { get; init; } = "";
    public string Text { get; init; } = ""; // Texto de la nota o nombre del acceso directo.
    public string Url { get; init; } = ""; // Dirección del acceso directo.
    public string Image { get; init; } = ""; // Archivo de la imagen, en la carpeta de datos.
}

// Dónde quedó un widget según la página, tras moverlo o estirarlo.
internal sealed record Placement(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("x")] int X,
    [property: JsonPropertyName("y")] int Y,
    [property: JsonPropertyName("w")] int W,
    [property: JsonPropertyName("h")] int H);

// Many: se pueden poner varios iguales.
internal sealed record WidgetKind(
    string Id, string Name, string Icon, int W, int H, int MinW, int MinH, bool Many, string Fill,
    string Shape = "suave");

// La cuadrícula: qué widgets existen y los cambios que se pueden hacer desde la página.
internal static partial class HomeLayout
{
    public const int Columns = 12;
    public const int MaxHeight = 12;
    public const int MaxNote = 1000;
    public const int MaxName = 40;
    private const int MaxUrl = 2000;
    private const int MaxRow = 200;
    private const int MaxWidgets = 40;

    public static readonly IReadOnlyList<WidgetKind> Kinds =
    [
        new("reloj", "Reloj y fecha", "🕒", 4, 2, 2, 1, false, "tarjeta"),
        new("clima", "Clima", "⛅", 3, 2, 2, 1, false, "tarjeta"),
        new("calendario", "Calendario", "📅", 4, 4, 3, 3, false, "tarjeta"),
        new("nota", "Nota", "📝", 4, 3, 2, 1, true, "tarjeta"),
        new("imagen", "Imagen", "🖼️", 3, 3, 1, 1, true, "nada"),
        new("enlace", "Acceso directo", "🔗", 2, 2, 1, 1, true, "tarjeta"),
        new("bloqueados", "Anuncios bloqueados", "🛡️", 3, 2, 2, 1, false, "tarjeta"),
        new("logo", "Logo", "🔷", 6, 2, 2, 1, false, "nada"),
        new("buscador", "Buscador", "🔍", 8, 1, 4, 1, false, "nada", "redonda"),
        new("favoritos", "Favoritos", "⭐", 10, 2, 3, 2, false, "nada"),
        new("recientes", "Sitios recientes", "🌐", 10, 2, 3, 2, false, "nada"),
    ];

    public static readonly IReadOnlyList<(string Id, string Name)> Shapes =
        [("suave", "Suave"), ("recta", "Recta"), ("redonda", "Redonda"), ("hoja", "Hoja")];

    public static readonly IReadOnlyList<(string Id, string Name)> Fills =
        [("tarjeta", "Tarjeta"), ("color", "Color"), ("borde", "Borde"), ("nada", "Sin fondo")];

    [GeneratedRegex("^[0-9a-f]{32}\\.(jpg|png)$")]
    private static partial Regex ImageName();

    public static WidgetKind? Kind(string? id) => Kinds.FirstOrDefault(k => k.Id == id);

    public static bool IsImageName(string? name) => name is not null && ImageName().IsMatch(name);

    public static List<HomeWidget> Default(bool clock, bool weather, bool favorites, bool recent)
    {
        var widgets = new List<HomeWidget>();
        var top = 1;
        if (clock || weather)
        {
            if (clock && weather)
            {
                Put("reloj", 3, 0, 3, 2);
                Put("clima", 6, 0, 3, 2);
            }
            else
            {
                Put(clock ? "reloj" : "clima", 4, 0, 4, 2);
            }

            top = 2;
        }

        Put("logo", 3, top, 6, 2);
        Put("buscador", 2, top + 2, 8, 1);
        var row = top + 3;
        if (favorites)
        {
            Put("favoritos", 1, row, 10, 2);
            row += 2;
        }

        if (recent) Put("recientes", 1, row, 10, 2);
        return widgets;

        void Put(string id, int x, int y, int w, int h) =>
            widgets.Add(New(Kind(id)!, id) with { X = x, Y = y, W = w, H = h });
    }

    // Los bloques de la versión anterior, colocados en filas como se veían.
    public static List<HomeWidget> FromBlocks(IEnumerable<HomeBlock?> blocks, string note)
    {
        var widgets = new List<HomeWidget>();
        var line = new List<HomeWidget>();
        var top = 0;
        foreach (var block in blocks)
        {
            if (Kind(block?.Id) is not { } kind || widgets.Concat(line).Any(w => w.Kind == kind.Id)) continue;

            var width = block!.Size switch
            {
                1 => 3,
                2 => 6,
                _ => kind.Id switch { "logo" => 6, "buscador" => 8, "favoritos" or "recientes" => 10, _ => 12 },
            };
            var widget = Fit(New(kind, NewId(kind)) with
            {
                W = width,
                H = kind.H,
                Text = kind.Id == "nota" ? Cut(note, MaxNote) : "",
            });
            if (line.Sum(w => w.W) + widget.W > Columns) Flush();
            line.Add(widget);
        }

        Flush();
        return widgets;

        void Flush()
        {
            if (line.Count == 0) return;

            var x = (Columns - line.Sum(w => w.W)) / 2;
            foreach (var widget in line)
            {
                widgets.Add(widget with { X = x, Y = top });
                x += widget.W;
            }

            top += line.Max(w => w.H);
            line.Clear();
        }
    }

    // El diseño inicial, sin perder las notas, imágenes y accesos que se hayan añadido.
    public static List<HomeWidget> Reset(IEnumerable<HomeWidget> current, bool weather)
    {
        var widgets = Default(true, weather, true, true);
        foreach (var own in current)
        {
            if (Kind(own.Kind) is not { Many: true } kind) continue;

            widgets.Add(FirstFree(widgets, own with { W = kind.W, H = kind.H, Shape = kind.Shape, Fill = kind.Fill }));
        }

        return widgets;
    }

    // Lo guardado puede venir de otra versión o estar editado a mano.
    public static List<HomeWidget> Clean(IEnumerable<HomeWidget?> widgets)
    {
        var result = new List<HomeWidget>();
        foreach (var widget in widgets)
        {
            if (result.Count >= MaxWidgets) break;
            if (widget is null || Kind(widget.Kind) is not { } kind) continue;
            if (!kind.Many && result.Any(w => w.Kind == kind.Id)) continue;

            var id = IsId(widget.Id, kind) && result.All(w => w.Id != widget.Id) ? widget.Id : NewId(kind);
            result.Add(Fit(widget with
            {
                Id = id,
                Shape = Shapes.Any(s => s.Id == widget.Shape) ? widget.Shape : kind.Shape,
                Fill = Fills.Any(f => f.Id == widget.Fill) ? widget.Fill : kind.Fill,
                Text = Cut(widget.Text, kind.Id == "nota" ? MaxNote : MaxName),
                Url = WebAddress(widget.Url) ?? "",
                Image = IsImageName(widget.Image) ? widget.Image : "",
            }));
        }

        Resolve(result, null);
        return result;
    }

    // Sin posición va al primer hueco; con ella (al soltarlo arrastrando), los demás le hacen sitio.
    public static HomeWidget? Add(
        List<HomeWidget> widgets, string? kindId, int? x = null, int? y = null, Size? size = null)
    {
        if (Kind(kindId) is not { } kind || widgets.Count >= MaxWidgets) return null;
        if (!kind.Many && widgets.Any(w => w.Kind == kind.Id)) return null;

        var widget = Fit(New(kind, NewId(kind)) with
        {
            W = size?.Width ?? kind.W,
            H = size?.Height ?? kind.H,
        });
        if (x is { } column && y is { } row)
        {
            widgets.Add(Fit(widget with { X = column, Y = row }));
            Resolve(widgets, widget.Id);
        }
        else
        {
            widgets.Add(FirstFree(widgets, widget));
        }

        return widgets.First(w => w.Id == widget.Id);
    }

    // Aplica lo que se movió o estiró en la página. Devuelve si cambió algo.
    public static bool Arrange(List<HomeWidget> widgets, IEnumerable<Placement?> places, string? moved)
    {
        var before = widgets.ToHashSet();
        foreach (var place in places)
        {
            var index = widgets.FindIndex(w => w.Id == place?.Id);
            if (index < 0) continue;

            widgets[index] = Fit(widgets[index] with { X = place!.X, Y = place.Y, W = place.W, H = place.H });
        }

        Resolve(widgets, moved);
        return !before.SetEquals(widgets);
    }

    // Sin personalizar, las filas que solo ocupaban widgets vacíos no dejan un hueco.
    public static List<HomeWidget> Compact(IReadOnlyList<HomeWidget> widgets, Func<HomeWidget, bool> visible)
    {
        var shown = widgets.Where(visible).ToList();
        var gone = widgets.Where(w => !visible(w)).SelectMany(Rows).ToHashSet();
        gone.ExceptWith(shown.SelectMany(Rows));
        return shown.Select(w => w with { Y = w.Y - gone.Count(row => row < w.Y) }).ToList();

        static IEnumerable<int> Rows(HomeWidget widget) => Enumerable.Range(widget.Y, widget.H);
    }

    // Dirección de un acceso directo: solo páginas web. Admite escribirla sin "https://".
    public static string? WebAddress(string? text)
    {
        text = text?.Trim() ?? "";
        if (text.Length == 0 || text.Length > MaxUrl || text.Any(char.IsWhiteSpace)) return null;

        if (!text.Contains("://")) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return null;

        return uri.Host.Contains('.') || uri.Host == "localhost" ? uri.AbsoluteUri : null;
    }

    public static string Cut(string? text, int max) =>
        text is null ? "" : text.Length > max ? text[..max] : text;

    private static HomeWidget New(WidgetKind kind, string id) => new()
    {
        Id = id, Kind = kind.Id, W = kind.W, H = kind.H, Shape = kind.Shape, Fill = kind.Fill,
    };

    private static string NewId(WidgetKind kind) =>
        kind.Many ? $"{kind.Id}-{Guid.NewGuid().ToString("N")[..8]}" : kind.Id;

    private static bool IsId(string? id, WidgetKind kind) =>
        !kind.Many
            ? id == kind.Id
            : id is not null && id.Length == kind.Id.Length + 9 && id.StartsWith(kind.Id + "-", StringComparison.Ordinal)
                && id[^8..].All(char.IsAsciiHexDigitLower);

    private static HomeWidget Fit(HomeWidget widget)
    {
        var kind = Kind(widget.Kind)!;
        var width = Math.Clamp(widget.W, kind.MinW, Columns);
        return widget with
        {
            W = width,
            H = Math.Clamp(widget.H, kind.MinH, MaxHeight),
            X = Math.Clamp(widget.X, 0, Columns - width),
            Y = Math.Clamp(widget.Y, 0, MaxRow),
        };
    }

    private static bool Overlaps(HomeWidget a, HomeWidget b) =>
        a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H;

    // El primer hueco libre, de arriba abajo y de izquierda a derecha.
    private static HomeWidget FirstFree(List<HomeWidget> widgets, HomeWidget widget)
    {
        for (var y = 0; y < MaxRow; y++)
        {
            for (var x = 0; x <= Columns - widget.W; x++)
            {
                var candidate = widget with { X = x, Y = y };
                if (!widgets.Any(other => Overlaps(candidate, other))) return candidate;
            }
        }

        return widget with { X = 0, Y = MaxRow };
    }

    // El que se acaba de tocar se queda donde está y los que choquen bajan hasta quedar libres.
    // Scripts/home.js hace lo mismo para enseñarlo mientras se arrastra.
    private static void Resolve(List<HomeWidget> widgets, string? first)
    {
        var placed = new List<HomeWidget>();
        foreach (var widget in widgets.OrderBy(w => w.Id == first ? 0 : 1).ThenBy(w => w.Y).ThenBy(w => w.X))
        {
            var current = widget;
            while (placed.Where(p => Overlaps(p, current)).ToList() is { Count: > 0 } hits)
            {
                current = current with { Y = hits.Max(h => h.Y + h.H) };
            }

            placed.Add(current);
        }

        widgets.Clear();
        widgets.AddRange(placed.OrderBy(w => w.Y).ThenBy(w => w.X));
    }
}
