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
