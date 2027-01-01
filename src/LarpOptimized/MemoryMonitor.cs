using System.Runtime.InteropServices;

namespace LarpOptimized;

// Memoria del navegador, en bytes, repartida según lo que hace cada proceso.
internal sealed record MemoryUse(long App, long Pages, long Graphics, long Engine)
{
    public long Total => App + Pages + Graphics + Engine;
}

// Suma la memoria privada (la cifra del Administrador de tareas) de este programa y de los
// procesos del motor web que ha arrancado. Es una sola consulta a Windows, muy barata.
internal static class MemoryMonitor
{
    private const string EngineName = "msedgewebview2.exe";

    private sealed record ProcessData(int Parent, string Name, long PrivateBytes);

    // engine: procesos que el motor dice tener, con su función.
    public static MemoryUse? Measure(IReadOnlyDictionary<int, EngineRole> engine)
    {
        var all = Snapshot();
        var own = Environment.ProcessId;
        if (!all.TryGetValue(own, out var app)) return null;

        // Además de los conocidos, los hijos del motor que no aparecen en su lista.
        var mine = new HashSet<int>(engine.Keys.Where(all.ContainsKey)) { own };
        var added = true;
        while (added)
        {
            added = false;
            foreach (var (id, data) in all)
            {
                if (mine.Contains(id) || !mine.Contains(data.Parent)) continue;
                if (!data.Name.Equals(EngineName, StringComparison.OrdinalIgnoreCase)) continue;

                mine.Add(id);
                added = true;
            }
        }

        long pages = 0, graphics = 0, rest = 0;
        foreach (var id in mine)
        {
            if (id == own) continue;

            var bytes = all[id].PrivateBytes;
            switch (engine.GetValueOrDefault(id, EngineRole.Other))
            {
                case EngineRole.Page: pages += bytes; break;
                case EngineRole.Graphics: graphics += bytes; break;
                default: rest += bytes; break;
            }
        }

        return new MemoryUse(app.PrivateBytes, pages, graphics, rest);
    }

    // NtQuerySystemInformation(SystemProcessInformation): posiciones de la estructura en 64 bits.
    private static Dictionary<int, ProcessData> Snapshot()
    {
        var found = new Dictionary<int, ProcessData>();
        if (IntPtr.Size != 8) return found;

        var size = 1 << 20;
        while (size <= 1 << 26)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                var status = NtQuerySystemInformation(5, buffer, size, out var needed);
                if (status == unchecked((int)0xC0000004)) // No cabe: se pide más.
                {
                    size = Math.Max(size * 2, needed + 65536);
                    continue;
                }

                if (status < 0) return found;

                var at = buffer;
                while (true)
                {
                    var name = Marshal.ReadIntPtr(at, 0x40);
                    var length = (ushort)Marshal.ReadInt16(at, 0x38) / 2;
                    found[(int)Marshal.ReadInt64(at, 0x50)] = new ProcessData(
                        (int)Marshal.ReadInt64(at, 0x58),
                        name == IntPtr.Zero ? "" : Marshal.PtrToStringUni(name, length),
                        Marshal.ReadInt64(at, 0x08));

                    var next = Marshal.ReadInt32(at);
                    if (next == 0) return found;

                    at += next;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        return found;
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(int kind, IntPtr buffer, int length, out int needed);
}

internal enum EngineRole
{
    Other,
    Page,
    Graphics,
}
