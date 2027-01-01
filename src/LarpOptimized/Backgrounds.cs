using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LarpOptimized;

// Fondos de la página de inicio: degradados (no pesan nada) o una imagen del usuario.
internal static class Backgrounds
{
    public const string None = "Sin fondo";
    public const string Custom = "Mi imagen";

    // La imagen viaja dentro de la página, que tiene un tamaño máximo.
    private const int MaxBytes = 500_000;

    public static readonly IReadOnlyDictionary<string, string> Gradients = new Dictionary<string, string>
    {
        ["Amanecer"] = "linear-gradient(160deg,#ff9a76,#e8597f 45%,#4b3f8f)",
        ["Mar"] = "linear-gradient(160deg,#0f2027,#1d5a6e 55%,#2c8c99)",
        ["Aurora"] = "linear-gradient(160deg,#0b1d3a,#146b6b 55%,#6fbf73)",
        ["Noche"] = "radial-gradient(ellipse at top,#34367a,#0b0c1d 70%)",
    };

    private static string FileIn(string folder) => Path.Combine(folder, "fondo.jpg");

    // Color que representa el fondo, para teñir con él el navegador; y si el fondo es oscuro.
    public static (Color Color, bool Dark)? Accent(string name, string folder)
    {
        switch (name)
        {
            case "Amanecer": return (Color.FromArgb(232, 89, 127), false);
            case "Mar": return (Color.FromArgb(44, 140, 153), true);
            case "Aurora": return (Color.FromArgb(20, 140, 120), true);
            case "Noche": return (Color.FromArgb(86, 90, 190), true);
        }

        if (name != Custom || !HasImage(folder)) return null;

        try
        {
            using var stream = new MemoryStream(File.ReadAllBytes(FileIn(folder)));
            using var image = Image.FromStream(stream);
            using var small = new Bitmap(image, 48, 48);
            return Dominant(small);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    // El tono vivo que más se repite: se reparten los píxeles en 24 tonos, pesando los más intensos.
    private static (Color Color, bool Dark) Dominant(Bitmap image)
    {
        var weights = new double[24];
        var sums = new double[24, 3];
        double light = 0;
        for (var x = 0; x < image.Width; x++)
        {
            for (var y = 0; y < image.Height; y++)
            {
                var pixel = image.GetPixel(x, y);
                var brightness = pixel.GetBrightness();
                light += brightness;

                var weight = pixel.GetSaturation() * (1 - Math.Abs(brightness - 0.5) * 2);
                var tone = (int)(pixel.GetHue() / 15) % 24;
                weights[tone] += weight;
                sums[tone, 0] += pixel.R * weight;
                sums[tone, 1] += pixel.G * weight;
                sums[tone, 2] += pixel.B * weight;
            }
        }

        var dark = light / (image.Width * image.Height) < 0.5;
        var best = Array.IndexOf(weights, weights.Max());
        if (weights[best] < 1) return (Color.Gray, dark); // Una foto en blanco y negro.

        return (Color.FromArgb(
            (int)(sums[best, 0] / weights[best]),
            (int)(sums[best, 1] / weights[best]),
            (int)(sums[best, 2] / weights[best])), dark);
    }

    public static bool HasImage(string folder) => File.Exists(FileIn(folder));

    // Valor CSS del fondo elegido, o null para el color normal del tema.
    public static string? Css(string name, string folder)
    {
        if (Gradients.TryGetValue(name, out var gradient)) return gradient;
        if (name != Custom) return null;

        try
        {
            var data = Convert.ToBase64String(File.ReadAllBytes(FileIn(folder)));
            return $"url(data:image/jpeg;base64,{data}) center/cover";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Guarda una copia reducida de la imagen elegida; el original no se toca.
    public static void Import(string source, string folder, int maxSide)
    {
        using var original = Image.FromFile(source);
        Straighten(original);

        var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        byte[] bytes = [];
        foreach (var (side, quality) in new[] { (maxSide, 82L), (maxSide, 68L), (1280, 68L), (1024, 55L), (800, 45L) })
        {
            var scale = Math.Min(1f, (float)side / Math.Max(original.Width, original.Height));
            using var copy = new Bitmap(
                Math.Max(1, (int)(original.Width * scale)), Math.Max(1, (int)(original.Height * scale)));
            using (var g = Graphics.FromImage(copy))
            {
                g.Clear(Color.Black); // Las zonas transparentes quedan negras.
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(original, 0, 0, copy.Width, copy.Height);
            }

            using var parameters = new EncoderParameters(1);
            parameters.Param[0] = new EncoderParameter(Encoder.Quality, quality);
            using var jpeg = new MemoryStream();
            copy.Save(jpeg, codec, parameters);
            bytes = jpeg.ToArray();
            if (bytes.Length <= MaxBytes) break;
        }

        Directory.CreateDirectory(folder);
        File.WriteAllBytes(FileIn(folder), bytes);
    }

    // Las fotos de teléfono suelen venir giradas, con la posición anotada aparte.
    private static void Straighten(Image image)
    {
        const int orientation = 0x0112;
        if (!image.PropertyIdList.Contains(orientation)) return;

        var turn = image.GetPropertyItem(orientation)?.Value?[0] switch
        {
            3 => RotateFlipType.Rotate180FlipNone,
            6 => RotateFlipType.Rotate90FlipNone,
            8 => RotateFlipType.Rotate270FlipNone,
            _ => RotateFlipType.RotateNoneFlipNone,
        };
        image.RotateFlip(turn);
    }
}
