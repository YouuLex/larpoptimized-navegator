using System.Text.Json;

namespace LarpOptimized;

internal sealed record Entry(string Url, string Title, DateTime Date);

// Pestañas abiertas la última vez y cuál se estaba viendo.
internal sealed record Session(List<Entry> Tabs, int Active);

// Historial, favoritos y sesión en archivos JSON dentro de AppData.
internal sealed class DataStore
{
    private const int MaxHistory = 1000;
    private readonly string _historyFile;
    private readonly string _favoritesFile;
    private readonly string _sessionFile;
    private string _savedSession = "";
    private bool _historyChanged;

    public DataStore(string folder)
    {
        Directory.CreateDirectory(folder);
        _historyFile = Path.Combine(folder, "historial.json");
        _favoritesFile = Path.Combine(folder, "favoritos.json");
        _sessionFile = Path.Combine(folder, "sesion.json");
        History = Load(_historyFile);
        Favorites = Load(_favoritesFile);
    }

    // Ordenados del más antiguo al más reciente.
    public List<Entry> History { get; }
    public List<Entry> Favorites { get; }

    public void AddVisit(string url, string title)
    {
        History.RemoveAll(e => e.Url == url);
        History.Add(new Entry(url, title, DateTime.Now));
        if (History.Count > MaxHistory) History.RemoveRange(0, History.Count - MaxHistory);
        _historyChanged = true;
    }

    public void SetTitle(string url, string title)
    {
        var index = History.FindLastIndex(e => e.Url == url);
        if (index < 0) return;

        History[index] = History[index] with { Title = title };
        _historyChanged = true;
    }

    public void RemoveVisit(string url)
    {
        History.RemoveAll(e => e.Url == url);
        _historyChanged = true;
    }

    public void ClearHistory()
    {
        History.Clear();
        _historyChanged = true;
        SaveHistory();
    }

    public bool IsFavorite(string url) => Favorites.Any(e => e.Url == url);

    public void ToggleFavorite(string url, string title)
    {
        if (Favorites.RemoveAll(e => e.Url == url) == 0)
        {
            Favorites.Add(new Entry(url, title, DateTime.Now));
        }

        Save(_favoritesFile, Favorites);
    }

    public void SaveHistory()
    {
        if (_historyChanged && Save(_historyFile, History)) _historyChanged = false;
    }

    public Session? LoadSession()
    {
        try
        {
            if (!File.Exists(_sessionFile)) return null;

            var session = JsonSerializer.Deserialize<Session>(File.ReadAllText(_sessionFile));
            var tabs = session?.Tabs?.Where(e => e?.Url is not null && e.Title is not null).ToList();
            return tabs is { Count: > 0 } ? new Session(tabs, session!.Active) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public void SaveSession(Session session)
    {
        var json = JsonSerializer.Serialize(session);
        if (json != _savedSession && Write(_sessionFile, json)) _savedSession = json;
    }

    public void DeleteSession()
    {
        try
        {
            File.Delete(_sessionFile);
            _savedSession = "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Errors.Log(ex);
        }
    }

    private static List<Entry> Load(string file)
    {
        try
        {
            if (!File.Exists(file)) return [];

            var entries = JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(file)) ?? [];
            return entries.Where(e => e?.Url is not null && e.Title is not null).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Se guarda una copia del archivo dañado antes de empezar de cero.
            try { File.Copy(file, file + ".bak", overwrite: true); }
            catch (Exception copy) when (copy is IOException or UnauthorizedAccessException) { }
            return [];
        }
    }

    private static bool Save(string file, List<Entry> entries) => Write(file, JsonSerializer.Serialize(entries));

    private static bool Write(string file, string json)
    {
        try
        {
            // Primero a un temporal, para no dejar el archivo a medias si se apaga el PC.
            File.WriteAllText(file + ".tmp", json);
            File.Move(file + ".tmp", file, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
