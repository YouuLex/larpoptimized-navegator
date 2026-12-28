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
    public static readonly IReadOnlyList<Theme> All =
    [
        Create("Claro", 0xDEE1E6, 0xFFFFFF, 0xF1F3F4, 0xEBEDF0, false, 0xEA580C, 0xFFF7ED, 0x431407),
        Create("Oscuro", 0x202124, 0x35363A, 0x202124, 0x2D2E31, true, 0x5F6368, 0xFFFFFF, 0xFB923C),
        Create("Océano", 0xBBDEFB, 0xF0F8FF, 0xDCEEFD, 0xD3EAFD, false, 0x1976D2, 0xFFFFFF, 0x0B2F57),
        Create("Bosque", 0x14281D, 0x234032, 0x14281D, 0x1D3428, true, 0x2E9E5B, 0xF0FDF4, 0x0F3320),
        Create("Morado", 0x221A33, 0x392C57, 0x221A33, 0x2E2346, true, 0x7C4DDB, 0xFAF5FF, 0x2A1259),
        Create("Atardecer", 0xFFD0B0, 0xFFF6F0, 0xFFE8DA, 0xFFE0CE, false, 0xDB2777, 0xFFF1F2, 0x500724),
    ];

    // Sin tema elegido se sigue el modo claro u oscuro de Windows.
    public static Theme Find(string? name) =>
        All.FirstOrDefault(t => t.Name == name) ?? All[WindowsUsesDarkMode() ? 1 : 0];

    private static bool WindowsUsesDarkMode() =>
        Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme", 1) is 0;

    private static Theme Create(string name, int strip, int toolbar, int field, int hover, bool dark,
        int logo, int mark, int arrow) =>
        new(name, Rgb(strip), Rgb(toolbar), Rgb(field), Rgb(hover),
            Rgb(dark ? 0xE8EAED : 0x202124), Rgb(dark ? 0xA0A6AD : 0x5F6368), dark,
            Rgb(logo), Rgb(mark), Rgb(arrow));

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
