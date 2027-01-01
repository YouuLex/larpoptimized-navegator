namespace LarpOptimized;

// Un bloque de la página de inicio: cuál es y cuánto ancho ocupa (1 = un cuarto, 2 = la mitad, 4 = todo).
internal sealed record HomeBlock(string Id, int Size);

internal sealed record BlockKind(string Id, string Name, int[] Sizes, int Size);

// Qué bloques existen y los cambios que se pueden hacer desde la página.
internal static class HomeLayout
{
    public const int MaxNote = 1000;

    // En el orden en que salen de fábrica.
    public static readonly IReadOnlyList<BlockKind> Kinds =
    [
        new("reloj", "Reloj y fecha", [1, 2, 4], 1),
        new("clima", "Clima", [1, 2, 4], 1),
        new("calendario", "Calendario", [1, 2, 4], 2),
        new("nota", "Nota", [1, 2, 4], 2),
        new("bloqueados", "Anuncios bloqueados", [1, 2, 4], 1),
        new("logo", "Logo", [2, 4], 4),
        new("buscador", "Buscador", [2, 4], 4),
        new("favoritos", "Favoritos", [2, 4], 4),
        new("recientes", "Sitios recientes", [2, 4], 4),
    ];

    public static BlockKind? Kind(string? id) => Kinds.FirstOrDefault(k => k.Id == id);

    public static List<HomeBlock> Default(bool clock, bool weather, bool favorites, bool recent) =>
        Kinds.Where(k => k.Id switch
            {
                "reloj" => clock,
                "clima" => weather,
                "favoritos" => favorites,
                "recientes" => recent,
                "logo" or "buscador" => true,
                _ => false,
            })
            .Select(k => new HomeBlock(k.Id, k.Size))
            .ToList();

    // Lo guardado puede venir de otra versión o estar editado a mano.
    public static List<HomeBlock> Clean(IEnumerable<HomeBlock?> blocks)
    {
        var result = new List<HomeBlock>();
        foreach (var block in blocks)
        {
            if (Kind(block?.Id) is not { } kind || result.Any(b => b.Id == kind.Id)) continue;

            result.Add(new HomeBlock(kind.Id, kind.Sizes.Contains(block!.Size) ? block.Size : kind.Size));
        }

        return result;
    }

    // Se coloca donde saldría de fábrica respecto a los que ya están.
    public static bool Add(List<HomeBlock> blocks, string? id)
    {
        if (Kind(id) is not { } kind || blocks.Any(b => b.Id == kind.Id)) return false;

        var order = Order(kind.Id);
        var index = blocks.FindIndex(b => Order(b.Id) > order);
        blocks.Insert(index < 0 ? blocks.Count : index, new HomeBlock(kind.Id, kind.Size));
        return true;
    }

    public static bool Remove(List<HomeBlock> blocks, string? id) => blocks.RemoveAll(b => b.Id == id) > 0;

    public static bool Move(List<HomeBlock> blocks, string? id, int step)
    {
        var from = blocks.FindIndex(b => b.Id == id);
        var to = from + Math.Sign(step);
        if (from < 0 || to == from || to < 0 || to >= blocks.Count) return false;

        (blocks[from], blocks[to]) = (blocks[to], blocks[from]);
        return true;
    }

    // Pasa al siguiente tamaño que admite ese bloque.
    public static bool Resize(List<HomeBlock> blocks, string? id)
    {
        var index = blocks.FindIndex(b => b.Id == id);
        if (index < 0 || Kind(id) is not { } kind) return false;

        var next = kind.Sizes[(Array.IndexOf(kind.Sizes, blocks[index].Size) + 1) % kind.Sizes.Length];
        blocks[index] = blocks[index] with { Size = next };
        return true;
    }

    // Orden que quedó tras arrastrar; lo que no venga en la lista se queda al final.
    public static bool Reorder(List<HomeBlock> blocks, IReadOnlyList<string?> ids)
    {
        var sorted = blocks
            .OrderBy(b => ids.TakeWhile(id => id != b.Id).Count())
            .ToList();
        if (sorted.SequenceEqual(blocks)) return false;

        blocks.Clear();
        blocks.AddRange(sorted);
        return true;
    }

    private static int Order(string id) => Kinds.TakeWhile(k => k.Id != id).Count();
}
