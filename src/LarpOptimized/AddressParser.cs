using System.Net;

namespace LarpOptimized;

// Convierte lo escrito en la barra de direcciones en una URL o en una búsqueda.
internal static class AddressParser
{
    private const string SearchUrl = "https://duckduckgo.com/?q=";

    public static string ToUrl(string input)
    {
        var text = input.Trim();

        // Solo se aceptan estos esquemas; "javascript:" y similares terminan como búsqueda.
        if (Uri.TryCreate(text, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeFile))
        {
            return uri.AbsoluteUri;
        }

        if (!text.Any(char.IsWhiteSpace))
        {
            var host = text.Split('/', '?', '#')[0].Split(':')[0];
            var isLocal = host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || (host.Count(c => c == '.') == 3 && IPAddress.TryParse(host, out _));
            var isDomain = host.Contains('.') && !host.StartsWith('.') && !host.EndsWith('.') && !host.Contains('@');

            if ((isLocal || isDomain)
                && Uri.TryCreate((isLocal ? "http://" : "https://") + text, UriKind.Absolute, out uri))
            {
                return uri.AbsoluteUri;
            }
        }

        return SearchUrl + Uri.EscapeDataString(text);
    }
}
