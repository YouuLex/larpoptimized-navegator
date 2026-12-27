using System.Security.Cryptography;
using System.Text.Json;

namespace LarpOptimized;

internal sealed record Update(int Build, string Url, string Sha256);

// Busca versiones nuevas en GitHub Releases. Solo funciona si el repositorio es público:
// nunca se debe incluir una clave de GitHub dentro del programa.
internal static class Updater
{
    private const string Repository = "YouuLex/larpoptimized-navegator";
    private const string AssetName = "LarpOptimized-Setup.exe";
    private const string TagPrefix = "prueba-";

    // Número de compilación que pone GitHub Actions (0 en compilaciones locales).
    public static int CurrentBuild => typeof(Updater).Assembly.GetName().Version?.Build ?? 0;

    public static async Task<Update?> FindAsync()
    {
        using var client = CreateClient(TimeSpan.FromSeconds(20));
        var json = await client.GetStringAsync($"https://api.github.com/repos/{Repository}/releases?per_page=30");
        using var releases = JsonDocument.Parse(json);
        Update? newest = null;

        foreach (var release in releases.RootElement.EnumerateArray())
        {
            var tag = release.GetProperty("tag_name").GetString() ?? "";
            if (!tag.StartsWith(TagPrefix, StringComparison.Ordinal)
                || !int.TryParse(tag.AsSpan(TagPrefix.Length), out var build)
                || build <= (newest?.Build ?? CurrentBuild))
            {
                continue;
            }

            foreach (var asset in release.GetProperty("assets").EnumerateArray())
            {
                if (asset.GetProperty("name").GetString() != AssetName) continue;

                var url = asset.GetProperty("browser_download_url").GetString() ?? "";
                var digest = asset.TryGetProperty("digest", out var value) ? value.GetString() ?? "" : "";

                // Sin huella SHA-256 no se instala nada.
                if (url.StartsWith($"https://github.com/{Repository}/", StringComparison.OrdinalIgnoreCase)
                    && digest.StartsWith("sha256:", StringComparison.Ordinal))
                {
                    newest = new Update(build, url, digest["sha256:".Length..]);
                }
            }
        }

        return newest;
    }

    public static async Task<string> DownloadAsync(Update update)
    {
        using var client = CreateClient(TimeSpan.FromMinutes(10));
        var file = Path.Combine(Path.GetTempPath(), $"LarpOptimized-Setup-{update.Build}.exe");

        await using (var source = await client.GetStreamAsync(update.Url))
        await using (var target = File.Create(file))
        {
            await source.CopyToAsync(target);
        }

        await using var downloaded = File.OpenRead(file);
        var hash = Convert.ToHexString(await SHA256.HashDataAsync(downloaded));
        if (!hash.Equals(update.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("El archivo descargado no coincide con el publicado.");
        }

        return file;
    }

    private static HttpClient CreateClient(TimeSpan timeout)
    {
        var client = new HttpClient { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LarpOptimized");
        return client;
    }
}
