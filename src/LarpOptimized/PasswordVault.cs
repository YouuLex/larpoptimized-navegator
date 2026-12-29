using System.Security.Cryptography;
using System.Text.Json;

namespace LarpOptimized;

internal sealed record Login(string Site, string User, string Password, DateTime Used);

// Contraseñas guardadas en claves.dat, cifrado con DPAPI: solo se abre desde la misma cuenta de Windows.
internal sealed class PasswordVault
{
    private sealed record Data(List<Login>? Logins, List<string>? Never);

    private readonly string _file;
    private readonly List<Login> _logins = [];
    private readonly List<string> _never = [];

    public PasswordVault(string folder)
    {
        _file = Path.Combine(folder, "claves.dat");
        try
        {
            if (!File.Exists(_file)) return;

            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(_file), null, DataProtectionScope.CurrentUser);
            var data = JsonSerializer.Deserialize<Data>(bytes);
            _logins.AddRange(data?.Logins ?? []);
            _never.AddRange(data?.Never ?? []);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or CryptographicException or JsonException)
        {
            // Si no se puede leer, tampoco se sobrescribe: así no se pierde lo que haya dentro.
            Errors.Log(ex);
            Available = false;
        }
    }

    public bool Available { get; private set; } = true;
    public IReadOnlyList<Login> All => _logins;
    public IReadOnlyList<string> NeverSites => _never;

    // Solo páginas cifradas, o las de este mismo equipo. El formato coincide con location.origin.
    public static string? SiteOf(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;

        var secure = uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);
        if (!secure) return null;

        var host = uri.HostNameType == UriHostNameType.IPv6 ? uri.Host : uri.IdnHost;
        return $"{uri.Scheme}://{host}{(uri.IsDefaultPort ? "" : ":" + uri.Port)}";
    }

    // Primero la que se usó más recientemente.
    public List<Login> For(string site) =>
        _logins.Where(l => l.Site == site).OrderByDescending(l => l.Used).ToList();

    public bool IsNever(string site) => _never.Contains(site);

    // La cuenta que está cambiando de clave: la que tenía la anterior o, si solo hay una, esa.
    public Login? Changing(string site, string previous)
    {
        var logins = For(site);
        return logins.FirstOrDefault(l => l.Password == previous) ?? (logins.Count == 1 ? logins[0] : null);
    }

    public bool Save(Login login)
    {
        _logins.RemoveAll(l => l.Site == login.Site && l.User == login.User);
        _logins.Add(login with { Used = DateTime.Now });
        _never.Remove(login.Site);
        return Write();
    }

    public void Touch(Login login)
    {
        var index = _logins.IndexOf(login);
        if (index < 0) return;

        _logins[index] = login with { Used = DateTime.Now };
        Write();
    }

    public bool Remove(Login login) => _logins.Remove(login) && Write();

    public bool Never(string site)
    {
        if (!_never.Contains(site)) _never.Add(site);
        return Write();
    }

    public bool Forget(string neverSite) => _never.Remove(neverSite) && Write();

    public void Clear()
    {
        _logins.Clear();
        _never.Clear();
        try
        {
            File.Delete(_file);
            Available = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Errors.Log(ex);
        }
    }

    private bool Write()
    {
        if (!Available) return false;

        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(new Data(_logins, _never));
            var encrypted = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllBytes(_file + ".tmp", encrypted);
            File.Move(_file + ".tmp", _file, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            Errors.Log(ex);
            return false;
        }
    }
}
