using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace LarpOptimized;

// Página de inicio: contenido, personalización, logos y clima.
internal sealed partial class MainForm
{
    private readonly ContextMenuStrip _homeMenu = new();
    private readonly SiteIcons _icons = new(Errors.Folder);
    private int _homeVersion; // Cambia al personalizar; así se sabe qué pestañas quedaron atrás.
    private WeatherNow? _weather;
    private DateTime _weatherDue;
    private bool _weatherBusy;

    // La página de inicio es "about:blank" al crearla y "data:" al volver con Atrás.
    private static bool IsHomeAddress(string url) =>
        url == "about:blank" || url.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase);

    private static bool IsShowingHome(BrowserTab tab) =>
        tab is { IsHome: true, IsClosed: false, View.CoreWebView2: { } core } && IsHomeAddress(core.Source);

    private string HomeHtml()
    {
        var weather = _settings.HomeWeather && _settings.WeatherPlace is { } place
            ? _weather ?? new WeatherNow("⏳", "…", $"Consultando el clima · {place.Name}")
            : null;

        return HomePage.Build(new HomeView(
            _theme,
            _settings.SearchEngine,
            _settings.BlockAds ? _settings.BlockedTotal : 0,
            _settings.HomeFavorites ? _store?.Favorites ?? [] : [],
            _settings.HomeRecent ? _store?.History ?? [] : [],
            _icons.DataUri,
            Backgrounds.Css(_settings.Background, _folder),
            _settings.HomeClock,
            CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('h'),
            weather,
            _homeVersion));
    }

    private bool UsesFahrenheit => _settings.Fahrenheit ?? !RegionInfo.CurrentRegion.IsMetric;

    private void ShowHome(BrowserTab tab)
    {
        tab.View.CoreWebView2?.NavigateToString(HomeHtml());
        Run(RefreshWeatherAsync);
    }

    private void GoHome()
    {
        if (_active is { } tab) ShowHome(tab);
    }

    // Tras un cambio: la pestaña visible se actualiza al momento y las demás al volver a ellas.
    private void RefreshHome()
    {
        _homeVersion++;
        if (_active is { } tab) Run(() => SyncHomeAsync(tab));
        Run(RefreshWeatherAsync);
    }

    // Pone al día una página de inicio sin volver a navegar, para no añadir pasos a "Atrás".
    private async Task SyncHomeAsync(BrowserTab tab)
    {
        if (!IsShowingHome(tab)) return;

        var core = tab.View.CoreWebView2;
        // Se comprueba dentro de la página: nunca debe escribirse esto en una web.
        const string isHome =
            "(location.protocol==='about:'||location.protocol==='data:')&&document.querySelector('meta[name=larp]')";
        try
        {
            var shown = await core.ExecuteScriptAsync("document.documentElement.dataset.v");
            if (tab.IsClosed) return;

            if (shown != $"\"{_homeVersion}\"")
            {
                var html = JsonSerializer.Serialize(HomeHtml());
                await core.ExecuteScriptAsync($"if({isHome}){{document.open();document.write({html});document.close()}}");
            }

            if (tab.IsClosed) return;

            await core.ExecuteScriptAsync(
                $"if({isHome}){{document.documentElement.style.cssText='{HomePage.Variables(_theme)}'}}");
            await PushWeatherAsync(core);
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            // La pestaña se cerró mientras tanto.
        }
    }

    // Solo cambia los textos de la tarjeta, sin tocar lo que se esté escribiendo en el buscador.
    private async Task PushWeatherAsync(CoreWebView2 core)
    {
        if (_weather is not { } now) return;

        var values = JsonSerializer.Serialize(new[] { now.Icon, now.Degrees, now.Detail });
        await core.ExecuteScriptAsync(
            "if(location.protocol==='about:'||location.protocol==='data:'){"
            + $"const v={values};['clima-icono','clima-grados','clima-detalle']"
            + ".forEach((id,i)=>{const e=document.getElementById(id);if(e)e.textContent=v[i]})}");
    }

    // Se consulta como mucho cada media hora, y solo con una página de inicio a la vista.
    private async Task RefreshWeatherAsync()
    {
        if (!_settings.HomeWeather || _settings.WeatherPlace is not { } place) return;
        if (_weatherBusy || DateTime.UtcNow < _weatherDue) return;

        _weatherBusy = true;
        var fahrenheit = UsesFahrenheit;
        WeatherNow now;
        var wait = TimeSpan.FromMinutes(30);
        try
        {
            now = await Weather.CurrentAsync(place, fahrenheit, _closing.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException
            or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            now = new WeatherNow("⚠️", "—", $"Clima no disponible · {place.Name}");
            wait = TimeSpan.FromMinutes(5);
        }
        finally
        {
            _weatherBusy = false;
        }

        if (IsDisposed) return;

        // Se cambió de ciudad o de unidad mientras llegaba la respuesta.
        if (_settings.WeatherPlace != place || UsesFahrenheit != fahrenheit)
        {
            await RefreshWeatherAsync();
            return;
        }

        _weather = now;
        _weatherDue = DateTime.UtcNow + wait;
        if (_active is { } tab && IsShowingHome(tab)) await PushWeatherAsync(tab.View.CoreWebView2);
    }

    // Las mismas opciones salen en Ajustes y en el botón "Personalizar" de la página.
    private void AddHomeItems(ToolStripItemCollection items)
    {
        AddItem(items, "Mostrar reloj y fecha", "",
            () => ChangeHome(() => _settings.HomeClock = !_settings.HomeClock), () => _settings.HomeClock);
        AddItem(items, "Mostrar el clima", "", ToggleWeather,
            () => _settings.HomeWeather && _settings.WeatherPlace is not null);
        AddItem(items, "Cambiar la ciudad del clima…", "", ChooseCity);
        AddItem(items, "Temperatura en °F", "", ToggleUnit, () => UsesFahrenheit);
        AddItem(items, "Mostrar favoritos", "",
            () => ChangeHome(() => _settings.HomeFavorites = !_settings.HomeFavorites), () => _settings.HomeFavorites);
        AddItem(items, "Mostrar sitios recientes", "",
            () => ChangeHome(() => _settings.HomeRecent = !_settings.HomeRecent), () => _settings.HomeRecent);
        items.Add(new ToolStripSeparator());

        var backgrounds = AddSubmenu(items, "Fondo").DropDownItems;
        foreach (var name in Backgrounds.Gradients.Keys.Prepend(Backgrounds.None))
        {
            AddItem(backgrounds, name, "",
                () => ChangeHome(() => _settings.Background = name), () => _settings.Background == name);
        }

        AddItem(backgrounds, Backgrounds.Custom, "", UseOwnImage, () => _settings.Background == Backgrounds.Custom);
        AddItem(backgrounds, "Elegir imagen…", "", ChooseImage);
    }

    private void ChangeHome(Action change)
    {
        change();
        SaveSettings();
        RefreshHome();
    }

    private void ShowHomeMenu()
    {
        RefreshChecks(_homeMenu.Items);
        _menuButton.Focus(); // Como en el menú principal: las teclas no deben quedarse en la página.
        _menuOwner = null;
        _homeMenu.Show(Cursor.Position, ToolStripDropDownDirection.AboveLeft);
    }

    private void ToggleWeather()
    {
        if (_settings.WeatherPlace is null) ChooseCity();
        else ChangeHome(() => _settings.HomeWeather = !_settings.HomeWeather);
    }

    private void ToggleUnit()
    {
        var fahrenheit = !UsesFahrenheit;
        ForgetWeather();
        ChangeHome(() => _settings.Fahrenheit = fahrenheit);
    }

    // La próxima vez se vuelve a consultar.
    private void ForgetWeather()
    {
        _weather = null;
        _weatherDue = default;
    }

    private void ChooseCity()
    {
        using var dialog = new WeatherDialog(_theme) { Icon = Icon };
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Selected is not { } place) return;

        ForgetWeather();
        ChangeHome(() =>
        {
            _settings.WeatherPlace = place;
            _settings.HomeWeather = true;
        });
    }

    private void UseOwnImage()
    {
        if (Backgrounds.HasImage(_folder)) ChangeHome(() => _settings.Background = Backgrounds.Custom);
        else ChooseImage();
    }

    private void ChooseImage()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Imagen de fondo",
            Filter = "Imágenes (JPG, PNG, BMP, GIF)|*.jpg;*.jpeg;*.png;*.bmp;*.gif",
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            UseWaitCursor = true;
            var width = Math.Clamp(Screen.FromControl(this).Bounds.Width, 1024, 1920);
            Backgrounds.Import(dialog.FileName, _folder, width);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
            or OutOfMemoryException or ExternalException)
        {
            Errors.Log(ex);
            MessageBox.Show(this, "No se pudo abrir esa imagen. Prueba con un archivo JPG o PNG.", "LarpOptimized");
            return;
        }
        finally
        {
            UseWaitCursor = false;
        }

        ChangeHome(() => _settings.Background = Backgrounds.Custom);
    }

    // Solo se conservan los logos de sitios que siguen en el historial o en favoritos.
    private void TrimIcons()
    {
        if (_store is { } store) _icons.Keep(store.History.Concat(store.Favorites).Select(e => e.Url));
    }
}
