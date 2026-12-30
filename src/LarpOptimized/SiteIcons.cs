using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace LarpOptimized;

// Logos de los sitios visitados, guardados en el equipo para la página de inicio.
// Salen de la propia página (no se piden a ningún servicio externo).
internal sealed class SiteIcons(string folder)
{
    private const int Side = 64;
    private readonly string _folder = Path.Combine(folder, "iconos");

    private static string NameFor(string url) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(HomePage.Host(url))))[..24] + ".png";

    public void Save(string url, Image icon)
    {
        try
        {
            var scale = Math.Min(1f, (float)Side / Math.Max(icon.Width, icon.Height));
            using var small = new Bitmap(Math.Max(1, (int)(icon.Width * scale)), Math.Max(1, (int)(icon.Height * scale)));
            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(icon, 0, 0, small.Width, small.Height);
            }

            using var png = new MemoryStream();
            small.Save(png, ImageFormat.Png);
            var bytes = png.ToArray();

            // Solo se escribe cuando cambia.
            var file = Path.Combine(_folder, NameFor(url));
            if (File.Exists(file) && File.ReadAllBytes(file).AsSpan().SequenceEqual(bytes)) return;

            Directory.CreateDirectory(_folder);
            File.WriteAllBytes(file, bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or ArgumentException or ExternalException)
        {
            Errors.Log(ex);
        }
    }

    // El logo listo para ponerlo dentro de la página, o null si no se tiene.
    public string? DataUri(string url)
    {
        try
        {
            var file = Path.Combine(_folder, NameFor(url));
            return File.Exists(file)
                ? "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(file))
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Borra los logos de sitios que ya no están en el historial ni en favoritos.
    public void Keep(IEnumerable<string> urls)
    {
        try
        {
            if (!Directory.Exists(_folder)) return;

            var wanted = urls.Select(NameFor).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var file in Directory.GetFiles(_folder))
            {
                if (!wanted.Contains(Path.GetFileName(file))) File.Delete(file);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Errors.Log(ex);
        }
    }
}
