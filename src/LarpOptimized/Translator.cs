using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LarpOptimized;

// Traducción con Google Translate: dentro de la página y, si eso falla, con su traductor web.
internal static class Translator
{
    private const string Suffix = ".translate.goog";

    // Servicio gratuito y sin clave, pero sin documentación oficial: puede limitarse o cambiar.
    private const string TextService = "https://translate.googleapis.com/translate_a/t?client=gtx&format=html&sl=auto&tl=";

    private static readonly HttpClient Client = CreateClient();
    private static readonly Regex Marked = new("<a i=\"?(\\d+)\"?>(.*?)</a>", RegexOptions.Singleline);
    private static readonly Regex Tags = new("<[^>]*>");

    public static readonly (string Code, string Name)[] Languages =
        [("es", "Español"), ("en", "Inglés"), ("pt", "Portugués"), ("fr", "Francés"), ("de", "Alemán")];

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LarpOptimized");
        return client;
    }

    // Cada grupo son los trozos de una misma frase o párrafo; se devuelven en el mismo orden.
    public static async Task<string[][]> TranslateAsync(string[][] groups, string language, CancellationToken cancel)
    {
        var answers = await SendAsync(groups.Select(Mark).ToArray(), language, cancel);
        var result = new string[groups.Length][];
        var apart = new List<int>();
        for (var i = 0; i < groups.Length; i++)
        {
            if (Split(answers[i], groups[i].Length) is { } pieces) result[i] = pieces;
            else apart.Add(i);
        }

        // Si la traducción cambió el orden de los trozos, se traducen por separado.
        if (apart.Count > 0)
        {
            // Los espacios y signos sueltos no necesitan traducción.
            var needed = apart.SelectMany(i => groups[i]).Where(NeedsTranslation).Select(Escape).ToArray();
            var singles = needed.Length > 0 ? await SendAsync(needed, language, cancel) : [];
            var next = 0;
            foreach (var i in apart)
            {
                result[i] = groups[i].Select(part => NeedsTranslation(part) ? Plain(singles[next++]) : part).ToArray();
            }
        }

        return result;
    }

    private static bool NeedsTranslation(string part) => part.Any(char.IsLetterOrDigit);

    // Las marcas <a i=N> indican dónde empieza cada trozo y el servicio las conserva.
    private static string Mark(string[] parts) => parts.Length == 1
        ? Escape(parts[0])
        : string.Concat(parts.Select((part, i) => $"<a i={i}>{Escape(part)}</a>"));

    private static string[]? Split(string answer, int count)
    {
        if (count == 1) return [Plain(answer)];

        var pieces = new string[count];
        Array.Fill(pieces, "");
        var last = -1;
        var end = 0;
        foreach (Match match in Marked.Matches(answer))
        {
            if (!int.TryParse(match.Groups[1].Value, out var index) || index < last || index >= count) return null;

            // Lo que quede fuera de las marcas se une al trozo anterior.
            var outside = answer[end..match.Index];
            if (last >= 0) pieces[last] += outside;
            pieces[index] += (last < 0 ? outside : "") + match.Groups[2].Value;
            last = index;
            end = match.Index + match.Length;
        }

        if (last < 0) return null;

        pieces[last] += answer[end..];
        return pieces.Select(Plain).ToArray();
    }

    private static string Escape(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private static string Plain(string html) => WebUtility.HtmlDecode(Tags.Replace(html, ""));

    private static async Task<string[]> SendAsync(string[] texts, string language, CancellationToken cancel)
    {
        using var content = new FormUrlEncodedContent(texts.Select(text => KeyValuePair.Create("q", text)));
        using var response = await Client.PostAsync(TextService + language, content, cancel);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancel));
        var root = document.RootElement;
        if (texts.Length == 1 && root.ValueKind == JsonValueKind.String) return [root.GetString()!];

        var items = root.EnumerateArray().ToList();
        // Con un solo texto puede llegar ["traducción","idioma"].
        if (texts.Length == 1 && items.Count > 0 && items[0].ValueKind == JsonValueKind.String)
        {
            return [items[0].GetString()!];
        }

        if (items.Count != texts.Length) throw new JsonException("Respuesta inesperada del traductor");

        return items
            .Select(item => (item.ValueKind == JsonValueKind.Array ? item[0] : item).GetString() ?? "")
            .ToArray();
    }

    public static bool IsTranslated(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Host.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase);

    // En translate.goog, los puntos del dominio se escriben "-" y los guiones "--".
    public static string Original(string url)
    {
        if (!IsTranslated(url)) return url;

        var uri = new Uri(url);
        var encoded = uri.Host[..^Suffix.Length];
        var query = uri.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !p.StartsWith("_x_tr_", StringComparison.Ordinal));

        return new UriBuilder(uri)
        {
            Host = string.Join('-', encoded.Split("--").Select(part => part.Replace('-', '.'))),
            Query = string.Join('&', query),
        }.Uri.AbsoluteUri;
    }

    public static string Url(string page, string language) =>
        $"https://translate.google.com/translate?sl=auto&tl={language}&u={Uri.EscapeDataString(Original(page))}";
}
