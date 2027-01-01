namespace LarpOptimized;

// Código que se inyecta en las páginas; está en la carpeta Scripts y viaja dentro del .exe.
internal static class Scripts
{
    public static readonly string YouTube = Load("youtube.js");
    public static readonly string Translate = Load("translate.js");
    public static readonly string Home = Load("home.js");

    private static string Load(string name)
    {
        using var stream = typeof(Scripts).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException("Falta el recurso " + name);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
