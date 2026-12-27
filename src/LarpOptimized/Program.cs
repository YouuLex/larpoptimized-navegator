namespace LarpOptimized;

internal static class Program
{
    private const string SuspendArgument = "--suspender-segundos=";

    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(ReadSuspendDelay(args)));
    }

    // 5 minutos por defecto. El argumento permite probar la suspensión sin esperar tanto.
    private static TimeSpan ReadSuspendDelay(string[] args)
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

        return TimeSpan.FromMinutes(5);
    }
}
