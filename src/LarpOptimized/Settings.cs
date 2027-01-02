using System.Text.Json;

namespace LarpOptimized;

// Preferencias del usuario, guardadas en ajustes.json.
internal sealed class Settings
{
    // Cada modo le quita trabajo a la tarjeta gráfica, para descartar fallos de su controlador.
    public static readonly IReadOnlyDictionary<string, string> VideoModes = new Dictionary<string, string>
    {
        ["Normal"] = "--disable-direct-composition-video-overlays",
        ["Video por software"] = "--disable-direct-composition-video-overlays --disable-accelerated-video-decode",
        ["Compatibilidad"] = "--disable-direct-composition",
        ["Sin aceleración"] = "--disable-gpu",
    };

    public string? Theme { get; set; }
    public string SearchEngine { get; set; } = "Google";
    public string VideoMode { get; set; } = "Normal";
    public bool BlockAds { get; set; } = true;
    // Modo ahorro: sin elección (null) se activa solo en equipos con poca memoria.
    public bool? SaverChoice { get; set; }
    public bool BatterySaver { get; set; } // Ajuste de versiones anteriores.
    public bool RestoreOnStart { get; set; }
    public bool SavePasswords { get; set; } = true;
    // Página de inicio.
    public bool HomeClock { get; set; } = true;
    public bool HomeWeather { get; set; }
    public Place? WeatherPlace { get; set; }
    // Sin elección (null) se usa la unidad de la región de Windows.
    public bool? Fahrenheit { get; set; }
    public bool HomeFavorites { get; set; } = true;
    public bool HomeRecent { get; set; } = true;
    // Widgets colocados en la cuadrícula; sin elección (null) salen los de versiones anteriores o los de fábrica.
    public List<HomeWidget>? Widgets { get; set; }
    // De versiones anteriores: bloques sin posición y el texto de la única nota.
    public List<HomeBlock>? Home { get; set; }
    public string Note { get; set; } = "";
    // Color elegido para los temas «Mi color».
    public int CustomColor { get; set; } = unchecked((int)0xFF7C4DDB);
    // Tras actualizarse, la siguiente vez que abre recupera las pestañas.
    public bool RestoreOnce { get; set; }
    public string Background { get; set; } = Backgrounds.None;
    public long BlockedTotal { get; set; }
    public List<string> AllowedSites { get; set; } = [];

    private static string FileIn(string folder) => Path.Combine(folder, "ajustes.json");

    public static Settings Load(string folder)
    {
        try
        {
            if (File.Exists(FileIn(folder)))
            {
                var loaded = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FileIn(folder))) ?? new Settings();
                loaded.AllowedSites ??= [];
                loaded.SearchEngine ??= "Google";
                loaded.VideoMode ??= "Normal";
                loaded.Background ??= Backgrounds.None;
                loaded.Note ??= "";
                if (loaded.Widgets is not null) loaded.Widgets = HomeLayout.Clean(loaded.Widgets);
                if (loaded.WeatherPlace is { Name: null } or { Region: null }) loaded.WeatherPlace = null;
                return loaded;
            }

            // Versiones anteriores solo guardaban el tema.
            var old = Path.Combine(folder, "tema.txt");
            if (File.Exists(old)) return new Settings { Theme = File.ReadAllText(old).Trim() };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Errors.Log(ex);
        }

        return new Settings();
    }

    public void Save(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(FileIn(folder) + ".tmp", JsonSerializer.Serialize(this));
            File.Move(FileIn(folder) + ".tmp", FileIn(folder), overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Errors.Log(ex);
        }
    }
}
