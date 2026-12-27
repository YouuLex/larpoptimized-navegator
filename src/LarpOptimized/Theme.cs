using System.Runtime.InteropServices;

namespace LarpOptimized;

// Colores de la interfaz. Para crear un tema nuevo basta con añadir una línea a All.
internal sealed record Theme(
    string Name, Color Strip, Color Toolbar, Color Field, Color Hover, Color Text, Color Muted, bool Dark)
{
    public static readonly IReadOnlyList<Theme> All =
    [
        Create("Claro", 0xDEE1E6, 0xFFFFFF, 0xF1F3F4, 0xEBEDF0, false),
        Create("Oscuro", 0x202124, 0x35363A, 0x202124, 0x2D2E31, true),
        Create("Océano", 0xBBDEFB, 0xF0F8FF, 0xDCEEFD, 0xD3EAFD, false),
        Create("Bosque", 0x14281D, 0x234032, 0x14281D, 0x1D3428, true),
        Create("Morado", 0x221A33, 0x392C57, 0x221A33, 0x2E2346, true),
        Create("Atardecer", 0xFFD0B0, 0xFFF6F0, 0xFFE8DA, 0xFFE0CE, false),
    ];

    private static Theme Create(string name, int strip, int toolbar, int field, int hover, bool dark) =>
        new(name, Rgb(strip), Rgb(toolbar), Rgb(field), Rgb(hover),
            Rgb(dark ? 0xE8EAED : 0x202124), Rgb(dark ? 0xA0A6AD : 0x5F6368), dark);

    private static Color Rgb(int value) => Color.FromArgb(unchecked((int)0xFF000000) | value);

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
