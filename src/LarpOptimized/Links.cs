using System.Diagnostics;
using System.IO.Pipes;

namespace LarpOptimized;

// Enlaces que llegan de otros programas cuando LarpOptimized es el navegador predeterminado.
internal static class Links
{
    // Una tubería por sesión de Windows, igual que la instancia única.
    private static readonly string PipeName = "LarpOptimized.Enlaces." + Process.GetCurrentProcess().SessionId;

    // Solo páginas web y archivos HTML de este equipo; cualquier otro argumento se ignora.
    public static string? Parse(string argument)
    {
        if (!Uri.TryCreate(argument, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) return uri.AbsoluteUri;

        var page = uri.IsFile && !uri.IsUnc && File.Exists(uri.LocalPath)
            && Path.GetExtension(uri.LocalPath).ToLowerInvariant() is ".html" or ".htm";
        return page ? uri.AbsoluteUri : null;
    }

    // Se los pasa a la copia que ya está abierta.
    public static void Send(IReadOnlyList<string> links)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(15000); // La otra copia puede estar todavía arrancando.
            using var writer = new StreamWriter(pipe) { AutoFlush = true };
            foreach (var link in links) writer.WriteLine(link);
            pipe.WaitForPipeDrain();
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
        {
            Errors.Log(ex);
        }
    }

    // Escucha mientras el navegador está abierto, sin ocupar ningún hilo.
    public static async Task ListenAsync(Action<string> received, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(stop);

                using var reader = new StreamReader(pipe);
                while (await reader.ReadLineAsync(stop) is { } line)
                {
                    if (Parse(line) is { } link) received(link);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Errors.Log(ex);
                await Task.Delay(1000);
            }
        }
    }
}
