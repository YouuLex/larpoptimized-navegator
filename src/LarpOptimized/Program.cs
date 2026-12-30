using System.Runtime.InteropServices;

namespace LarpOptimized;

internal static class Program
{
    private const string SuspendArgument = "--suspender-segundos=";
    private const string RecoveredArgument = "--recuperado";
    private const string MemoryArgument = "--ram-mb=";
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
        var suspend = ReadNumber(args, SuspendArgument) is int seconds && seconds >= 5
            ? TimeSpan.FromSeconds(seconds)
            : (TimeSpan?)null;
        var memory = ReadNumber(args, MemoryArgument) ?? PhysicalMemoryMb();
        Application.Run(new MainForm(suspend, showMessage, args.Contains(RecoveredArgument), links, memory));
    }

    // Antes de arrancar una copia nueva hay que soltar la marca de instancia única.
    public static void ReleaseInstance()
    {
        _instance?.Dispose();
        _instance = null;
    }

    // Permiten probar la suspensión y el modo automático sin esperar ni cambiar de equipo.
    private static int? ReadNumber(string[] args, string name)
    {
        foreach (var arg in args)
        {
            if (arg.StartsWith(name, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(arg.AsSpan(name.Length), out var value))
            {
                return value;
            }
        }

        return null;
    }

    // Memoria instalada que ve Windows; 0 si no se puede saber.
    private static int PhysicalMemoryMb()
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref status) ? (int)(status.TotalPhysical / (1024 * 1024)) : 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint Load;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile,
            TotalVirtual, AvailableVirtual, AvailableExtended;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string name);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
}
