namespace LarpOptimized;

// Un error inesperado se anota y se avisa una vez, sin cerrar el navegador.
internal static class Errors
{
    private static bool _shown;

    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LarpOptimized");

    public static void Log(Exception? error)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var file = Path.Combine(Folder, "errores.log");
            if (File.Exists(file) && new FileInfo(file).Length > 512 * 1024) File.Delete(file);
            File.AppendAllText(file, $"{DateTime.Now:s} {error}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sin registro no hay nada más que hacer.
        }
    }

    public static void Report(Exception error)
    {
        Log(error);
        if (_shown) return;

        _shown = true;
        MessageBox.Show(
            "Ocurrió un error inesperado. El navegador sigue abierto; si algo va mal, ciérralo y vuelve a abrirlo.\n\n"
            + "Detalles en " + Path.Combine(Folder, "errores.log"),
            "LarpOptimized");
    }
}
