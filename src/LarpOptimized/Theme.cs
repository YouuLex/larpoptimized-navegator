using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace LarpOptimized;

// Colores de la interfaz. Para crear un tema nuevo basta con añadir una línea a All.
internal sealed record Theme(
    string Name, Color Strip, Color Toolbar, Color Field, Color Hover, Color Text, Color Muted, bool Dark,
    Color Logo, Color Mark, Color Arrow)
{
    // Temas que se generan a partir de un color.
    public const string OwnLight = "Mi color, claro";
    public const string OwnDark = "Mi color, oscuro";
    public const string FromBackground = "Según mi fondo";

    public static readonly IReadOnlyList<Theme> All =
    [
        Create("Claro", 0xDEE1E6, 0xFFFFFF, 0xF1F3F4, 0xEBEDF0, false, 0xEA580C, 0xFFF7ED, 0x431407),
        Create("Oscuro", 0x202124, 0x35363A, 0x202124, 0x2D2E31, true, 0x5F6368, 0xFFFFFF, 0xFB923C),
        Create("Océano", 0xBBDEFB, 0xF0F8FF, 0xDCEEFD, 0xD3EAFD, false, 0x1976D2, 0xFFFFFF, 0x0B2F57),
        Create("Bosque", 0x14281D, 0x234032, 0x14281D, 0x1D3428, true, 0x2E9E5B, 0xF0FDF4, 0x0F3320),
        Create("Morado", 0x221A33, 0x392C57, 0x221A33, 0x2E2346, true, 0x7C4DDB, 0xFAF5FF, 0x2A1259),
        Create("Atardecer", 0xFFD0B0, 0xFFF6F0, 0xFFE8DA, 0xFFE0CE, false, 0xDB2777, 0xFFF1F2, 0x500724),
        Create("Rosa", 0xF8CFE0, 0xFFF5F9, 0xFCE7F0, 0xFADBE9, false, 0xE11D74, 0xFFF1F7, 0x500730),
        Create("Menta", 0xC4EBDD, 0xF4FCF9, 0xE1F5EE, 0xD5F0E7, false, 0x0F9D76, 0xF0FDF9, 0x063B2D),
        Create("Café", 0x2A211C, 0x43352C, 0x2A211C, 0x382C25, true, 0xA9744F, 0xFFF8F1, 0x2B180B),
        Create("Grafito", 0x2B2F36, 0x3F454F, 0x2B2F36, 0x353A43, true, 0x64748B, 0xF8FAFC, 0x0F172A),
        Create("Negro", 0x000000, 0x121212, 0x000000, 0x1C1C1C, true, 0x3F3F46, 0xFFFFFF, 0x38BDF8),
    ];

    // Todo el navegador a juego con un color: las superficies toman su tono y el logo, el color.
    public static Theme FromColor(string name, Color seed, bool dark)
    {
        var hue = seed.GetHue();
        var saturation = seed.GetSaturation() < 0.08f ? 0 : seed.GetSaturation(); // Los grises siguen grises.
        Color Tone(float most, float light) => Hsl(hue, Math.Min(saturation, most), light);
        var strong = saturation == 0 ? 0 : Math.Clamp(saturation, 0.5f, 0.85f);

        return dark
            ? Build(name, Tone(0.3f, 0.10f), Tone(0.25f, 0.18f), Tone(0.3f, 0.11f), Tone(0.25f, 0.15f), true,
                Filled(hue, strong, 0.45f), Color.White, Hsl(hue, strong, 0.13f))
            : Build(name, Tone(0.55f, 0.875f), Tone(0.5f, 0.975f), Tone(0.45f, 0.935f), Tone(0.45f, 0.90f), false,
                Filled(hue, strong, 0.42f), Hsl(hue, strong, 0.97f), Hsl(hue, strong, 0.14f));
    }

    // Color de relleno del logo. Los amarillos y verdes son muy luminosos: se oscurecen para que lo claro
    // que va encima se vea.
    private static Color Filled(float hue, float saturation, float light)
    {
        static double Linear(byte value) => Math.Pow((value / 255.0 + 0.055) / 1.055, 2.4);
        var color = Hsl(hue, saturation, light);
        while (0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B) > 0.27)
        {
            color = Hsl(hue, saturation, light -= 0.02f);
        }

        return color;
    }

    private static Color Hsl(float hue, float saturation, float light)
    {
        var chroma = (1 - Math.Abs(2 * light - 1)) * saturation;
        var part = hue / 60f;
        var second = chroma * (1 - Math.Abs(part % 2 - 1));
        var (r, g, b) = (int)part switch
        {
            0 => (chroma, second, 0f),
            1 => (second, chroma, 0f),
            2 => (0f, chroma, second),
            3 => (0f, second, chroma),
            4 => (second, 0f, chroma),
            _ => (chroma, 0f, second),
        };
        var add = light - chroma / 2;
        int Byte(float value) => Math.Clamp((int)Math.Round((value + add) * 255), 0, 255);
        return Color.FromArgb(Byte(r), Byte(g), Byte(b));
    }

    // Sin tema elegido se sigue el modo claro u oscuro de Windows.
    public static Theme Find(string? name) =>
        All.FirstOrDefault(t => t.Name == name) ?? All[WindowsUsesDarkMode() ? 1 : 0];

    private static bool WindowsUsesDarkMode() =>
        Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme", 1) is 0;

    private static Theme Create(string name, int strip, int toolbar, int field, int hover, bool dark,
        int logo, int mark, int arrow) =>
        Build(name, Rgb(strip), Rgb(toolbar), Rgb(field), Rgb(hover), dark, Rgb(logo), Rgb(mark), Rgb(arrow));

    private static Theme Build(string name, Color strip, Color toolbar, Color field, Color hover, bool dark,
        Color logo, Color mark, Color arrow) =>
        new(name, strip, toolbar, field, hover,
            Rgb(dark ? 0xE8EAED : 0x202124), Rgb(dark ? 0xA0A6AD : 0x5F6368), dark, logo, mark, arrow);

    private static Color Rgb(int value) => Color.FromArgb(unchecked((int)0xFF000000) | value);

    // Dibuja el logo con los colores del tema, en los tamaños que usa Windows para la ventana.
    public Icon CreateIcon()
    {
        int[] sizes = [16, 20, 24, 32, 48, 64];
        var images = sizes.Select(DrawLogo).ToList();

        // Formato .ico: cabecera, una entrada por tamaño y después las imágenes en PNG.
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((short)0);
        writer.Write((short)1);
        writer.Write((short)sizes.Length);
        var offset = 6 + 16 * sizes.Length;
        for (var i = 0; i < sizes.Length; i++)
        {
            writer.Write((byte)sizes[i]);
            writer.Write((byte)sizes[i]);
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write(images[i].Length);
            writer.Write(offset);
            offset += images[i].Length;
        }
        images.ForEach(writer.Write);
        writer.Flush();
        stream.Position = 0;
        return new Icon(stream);
    }

    // Mismas coordenadas (sobre 256) que logo.svg.
    private byte[] DrawLogo(int size)
    {
        using var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(size / 256f, size / 256f);

        using var square = new GraphicsPath();
        square.AddArc(0, 0, 112, 112, 180, 90);
        square.AddArc(144, 0, 112, 112, 270, 90);
        square.AddArc(144, 144, 112, 112, 0, 90);
        square.AddArc(0, 144, 112, 112, 90, 90);
        square.CloseFigure();
        using var fill = new SolidBrush(Logo);
        g.FillPath(fill, square);

        using var mark = RoundPen(Mark, 36);
        g.DrawLines(mark, [new Point(84, 52), new Point(84, 204), new Point(196, 204)]);
        using var arrow = RoundPen(Arrow, 20);
        g.DrawLine(arrow, 134, 154, 188, 100);
        g.DrawLines(arrow, [new Point(146, 90), new Point(198, 90), new Point(198, 142)]);

        using var png = new MemoryStream();
        bitmap.Save(png, ImageFormat.Png);
        return png.ToArray();
    }

    private static Pen RoundPen(Color color, float width) =>
        new(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

    // Barra de título oscura o clara. Las versiones antiguas de Windows 10 lo ignoran.
    public void ApplyTitleBar(IntPtr handle)
    {
        var dark = Dark ? 1 : 0;
        _ = DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}

// Dibujo de los menús. El texto desactivado usa el gris del tema: el de Windows no se lee en temas oscuros.
internal sealed class MenuRenderer(Theme theme) : ToolStripProfessionalRenderer(new MenuColors(theme))
{
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if (e.Item.Enabled)
        {
            base.OnRenderItemText(e);
            return;
        }

        TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, theme.Muted, e.TextFormat);
    }
}

// Colores del menú desplegable.
internal sealed class MenuColors(Theme theme) : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => theme.Toolbar;
    public override Color ImageMarginGradientBegin => theme.Toolbar;
    public override Color ImageMarginGradientMiddle => theme.Toolbar;
    public override Color ImageMarginGradientEnd => theme.Toolbar;
    public override Color MenuItemSelected => theme.Field;
    public override Color MenuItemBorder => theme.Muted;
    public override Color MenuBorder => theme.Muted;
    public override Color SeparatorDark => theme.Muted;
    public override Color SeparatorLight => theme.Toolbar;
    public override Color CheckBackground => Color.Gainsboro;
    public override Color CheckSelectedBackground => Color.White;
}
