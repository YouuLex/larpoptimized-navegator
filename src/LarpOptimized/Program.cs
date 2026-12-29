using System.Runtime.InteropServices;

namespace LarpOptimized;

internal static class Program
{
    private const string SuspendArgument = "--suspender-segundos=";
    private const string RecoveredArgument = "--recuperado";
    private static Mutex? _instance;

    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        // Direcciones que manda Windows al abrir un enlace con este navegador.
        var links = args.Select(Links.Parse).OfType<string>().ToList();

        // Una sola instancia: dos a la vez se pisarían el historial y los favoritos.
        var showMessage = RegisterWindowMessage("LarpOptimized.Mostrar");
        _instance = new Mutex(true, "LarpOptimized.Instancia", out var first);
        if (!first)
        {
            AllowSetForegroundWindow(-1);
            if (links.Count > 0) Links.Send(links);
            else PostMessage(0xFFFF /* todas las ventanas */, showMessage, IntPtr.Zero, IntPtr.Zero);
            return;
        }

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Errors.Report(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Errors.Log(e.ExceptionObject as Exception);
        Application.Run(new MainForm(ReadSuspendDelay(args), showMessage, args.Contains(RecoveredArgument), links));
    }

    // Antes de arrancar una copia nueva hay que soltar la marca de instancia única.
    public static void ReleaseInstance()
    {
        _instance?.Dispose();
        _instance = null;
    }

    // Permite probar la suspensión sin esperar minutos.
    private static TimeSpan? ReadSuspendDelay(string[] args)
    {
        foreach (var arg in args)
        {
            if (arg.StartsWith(SuspendArgument, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(arg.AsSpan(SuspendArgument.Length), out var seconds)
                && seconds >= 5)
            {
                return TimeSpan.FromSeconds(seconds);
            }
        }

        return null;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string name);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
}
