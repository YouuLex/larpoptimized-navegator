namespace LarpOptimized;

// Traducción con el servicio web de Google Translate (solo páginas públicas).
internal static class Translator
{
    private const string Suffix = ".translate.goog";

    public static readonly (string Code, string Name)[] Languages =
        [("es", "Español"), ("en", "Inglés"), ("pt", "Portugués"), ("fr", "Francés"), ("de", "Alemán")];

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
