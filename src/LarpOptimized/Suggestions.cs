using System.Globalization;

namespace LarpOptimized;

internal sealed record Suggestion(string Url, string Title, bool Favorite);

// Qué ofrecer mientras se escribe en la barra, a partir del historial y los favoritos.
internal static class Suggestions
{
    public static List<Suggestion> Find(string text, IEnumerable<Entry> favorites, IEnumerable<Entry> history, int max = 6)
    {
        var query = text.Trim();
        var bare = Bare(query);
        if (bare.Length == 0) return [];

        var seen = new HashSet<string>();
        return favorites.Select(e => (Page: e, Favorite: true))
            .Concat(history.Select(e => (Page: e, Favorite: false)))
            .Where(c => seen.Add(c.Page.Url)) // Si está en los dos sitios, cuenta como favorito.
            .Select(c => (c.Page, c.Favorite, Rank: Rank(c.Page, query, bare)))
            .Where(c => c.Rank is not null)
            .OrderBy(c => c.Rank)
            .ThenByDescending(c => c.Favorite)
            .ThenByDescending(c => IsHomePage(c.Page.Url))
            .ThenByDescending(c => c.Page.Date)
            .Take(max)
            .Select(c => new Suggestion(c.Page.Url, c.Page.Title, c.Favorite))
            .ToList();
    }

    // La dirección como se suele escribir: sin "https://" ni "www.".
    public static string Bare(string url)
    {
        foreach (var prefix in new[] { "https://", "http://", "www." })
        {
            if (url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) url = url[prefix.Length..];
        }

        return url;
    }

    // 0: la dirección empieza así; 1: una palabra del título; 2: aparece en cualquier parte.
    private static int? Rank(Entry page, string query, string bare)
    {
        var url = Bare(page.Url);
        if (url.StartsWith(bare, StringComparison.OrdinalIgnoreCase)) return 0;

        // Sin distinguir mayúsculas ni tildes: "musica" encuentra "Música".
        var at = CultureInfo.CurrentCulture.CompareInfo.IndexOf(
            page.Title, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);
        if (at == 0 || (at > 0 && !char.IsLetterOrDigit(page.Title[at - 1]))) return 1;

        return at > 0 || url.Contains(bare, StringComparison.OrdinalIgnoreCase) ? 2 : null;
    }

    private static bool IsHomePage(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.PathAndQuery == "/";
}
