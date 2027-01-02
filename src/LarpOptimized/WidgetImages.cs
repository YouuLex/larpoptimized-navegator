using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LarpOptimized;

// Copias reducidas de las imágenes que el usuario pone como widgets. El original no se toca.
internal static class WidgetImages
{
    private const int MaxSide = 720;
    private const int MaxPng = 300_000;

    private static string FileIn(string data, string name) => Path.Combine(data, "widgets", name);

    public static (string Name, Size Size) Import(string source, string data)
    {
        using var original = Image.FromFile(source);
        var format = original.RawFormat.Guid;
        Backgrounds.Straighten(original);

        var scale = Math.Min(1f, (float)MaxSide / Math.Max(original.Width, original.Height));
        using var copy = new Bitmap(
            Math.Max(1, (int)(original.Width * scale)), Math.Max(1, (int)(original.Height * scale)));
        using (var g = Graphics.FromImage(copy))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(original, 0, 0, copy.Width, copy.Height);
        }

        // Los PNG y GIF se guardan como PNG para conservar la transparencia, si no pesan demasiado.
        var extension = "png";
        using var bytes = new MemoryStream();
        if (format == ImageFormat.Png.Guid || format == ImageFormat.Gif.Guid) copy.Save(bytes, ImageFormat.Png);
        if (bytes.Length == 0 || bytes.Length > MaxPng)
        {
            extension = "jpg";
            bytes.SetLength(0);
            SaveJpeg(copy, bytes);
        }

        var name = $"{Guid.NewGuid():N}.{extension}";
        Directory.CreateDirectory(Path.Combine(data, "widgets"));
        File.WriteAllBytes(FileIn(data, name), bytes.ToArray());
        return (name, copy.Size);
    }

    private static void SaveJpeg(Bitmap image, Stream target)
    {
        // JPEG no tiene transparencia: lo transparente queda blanco.
        using var flat = new Bitmap(image.Width, image.Height);
        using (var g = Graphics.FromImage(flat))
        {
            g.Clear(Color.White);
            g.DrawImage(image, 0, 0, image.Width, image.Height);
        }

        var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using var parameters = new EncoderParameters(1);
        parameters.Param[0] = new EncoderParameter(Encoder.Quality, 82L);
        flat.Save(target, codec, parameters);
    }

    // La imagen lista para ponerla dentro de la página, o null si ya no está.
    public static string? DataUri(string data, string? name)
    {
        if (!HomeLayout.IsImageName(name)) return null;

        try
        {
            var type = name!.EndsWith(".png", StringComparison.Ordinal) ? "png" : "jpeg";
            return $"data:image/{type};base64,{Convert.ToBase64String(File.ReadAllBytes(FileIn(data, name)))}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static void Delete(string data, string? name)
    {
        if (!HomeLayout.IsImageName(name)) return;

        try
        {
            File.Delete(FileIn(data, name!));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Errors.Log(ex);
        }
    }
}
