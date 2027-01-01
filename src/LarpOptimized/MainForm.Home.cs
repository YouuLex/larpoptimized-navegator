using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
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

    private IReadOnlyList<HomeBlock> Blocks =>
        _settings.Home ?? HomeLayout.Default(
            _settings.HomeClock, _settings.HomeWeather && _settings.WeatherPlace is not null,
            _settings.HomeFavorites, _settings.HomeRecent);

    private bool HasBlock(string id) => Blocks.Any(b => b.Id == id);

    // Cambia con cada ajuste, cada día (calendario) y al entrar o salir del modo organizar.
    private string HomeVersion(BrowserTab tab) =>
        $"{_homeVersion}.{DateTime.Today:yyyyMMdd}.{(tab.EditingHome ? 1 : 0)}";

    private string HomeHtml(BrowserTab tab)
    {
        var weather = _settings.WeatherPlace is { } place && HasBlock("clima")
            ? _weather ?? new WeatherNow("⏳", "…", $"Consultando el clima · {place.Name}")
            : null;

        return HomePage.Build(new HomeView(
            _theme,
            _settings.SearchEngine,
            _settings.BlockAds ? _settings.BlockedTotal : 0,
            _store?.Favorites ?? [],
            _store?.History ?? [],
            _icons.DataUri,
            Backgrounds.Css(_settings.Background, _folder),
            Blocks,
            tab.EditingHome,
            _settings.Note,
            CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('h'),
            weather,
            DateTime.Today,
            HomeVersion(tab)));
    }

    private bool UsesFahrenheit => _settings.Fahrenheit ?? !RegionInfo.CurrentRegion.IsMetric;

    private void ShowHome(BrowserTab tab)
    {
        tab.EditingHome = false;
        tab.View.CoreWebView2?.NavigateToString(HomeHtml(tab));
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

            if (shown != $"\"{HomeVersion(tab)}\"")
            {
                var html = JsonSerializer.Serialize(HomeHtml(tab));
                // Al reescribirla no debe saltar arriba del todo.
                await core.ExecuteScriptAsync(
                    $"if({isHome}){{const y=scrollY;document.open();document.write({html});document.close();scrollTo(0,y)}}");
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
        if (_settings.WeatherPlace is not { } place || !HasBlock("clima")) return;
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
        AddItem(items, "Organizar los bloques", "", OrganizeHome, () => _active is { EditingHome: true });
        var widgets = AddSubmenu(items, "Mostrar en la página").DropDownItems;
        foreach (var kind in HomeLayout.Kinds)
        {
            AddItem(widgets, kind.Name, "", () => ToggleBlock(kind.Id), () => HasBlock(kind.Id));
        }

        AddItem(items, "Cambiar la ciudad del clima…", "", ChooseCity);
        AddItem(items, "Temperatura en °F", "", ToggleUnit, () => UsesFahrenheit);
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
        if (_settings.Theme == Theme.FromBackground) ApplyTheme(CurrentTheme()); // Sigue al fondo nuevo.
        RefreshHome();
    }

    // Aplica un cambio a los bloques; solo se guarda si cambió algo.
    private void ChangeBlocks(Func<List<HomeBlock>, bool> change)
    {
        var blocks = Blocks.ToList();
        if (!change(blocks)) return;

        ChangeHome(() => _settings.Home = blocks);
    }

    private void ToggleBlock(string id)
    {
        if (HasBlock(id)) ChangeBlocks(blocks => HomeLayout.Remove(blocks, id));
        else if (id == "clima" && _settings.WeatherPlace is null) ChooseCity();
        else ChangeBlocks(blocks => HomeLayout.Add(blocks, id));
    }

    private void OrganizeHome()
    {
        if (_active is not { } tab) return;

        if (!IsShowingHome(tab))
        {
            tab.OrganizeNext = true; // Al terminar de cargar la página de inicio.
            ShowHome(tab);
            return;
        }

        tab.EditingHome = !tab.EditingHome;
        Run(() => SyncHomeAsync(tab));
    }

    // Lo que pide la página de inicio al organizar los bloques o escribir la nota.
    private void OnHomeMessage(BrowserTab tab, CoreWebView2WebMessageReceivedEventArgs e)
    {
        // Solo se atiende a la propia página de inicio: una web no puede cambiarla.
        if (!IsHomeAddress(e.Source) || !IsShowingHome(tab)) return;

        HomeMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<HomeMessage>(e.WebMessageAsJson);
        }
        catch (JsonException)
        {
            return;
        }

        // Fuera del evento del motor: redibujar o abrir un diálogo dentro de él no es seguro.
        if (message is { Kind: "inicio" }) BeginInvoke(() => { if (!tab.IsClosed) HandleHome(tab, message); });
    }

    private void HandleHome(BrowserTab tab, HomeMessage message)
    {
        switch (message.Op)
        {
            case "organizar":
                tab.EditingHome = !tab.EditingHome;
                Run(() => SyncHomeAsync(tab));
                break;
            case "poner" when message.Id == "clima" && _settings.WeatherPlace is null:
                ChooseCity();
                break;
            case "poner":
                ChangeBlocks(blocks => HomeLayout.Add(blocks, message.Id));
                break;
            case "quitar":
                ChangeBlocks(blocks => HomeLayout.Remove(blocks, message.Id));
                break;
            case "mover":
                ChangeBlocks(blocks => HomeLayout.Move(blocks, message.Id, message.Step));
                break;
            case "tamano":
                ChangeBlocks(blocks => HomeLayout.Resize(blocks, message.Id));
                break;
            case "orden" when message.Ids is { Length: <= 32 } ids:
                ChangeBlocks(blocks => HomeLayout.Reorder(blocks, ids));
                break;
            case "restablecer":
                var factory = HomeLayout.Default(true, _settings.WeatherPlace is not null, true, true);
                ChangeHome(() => _settings.Home = factory);
                break;
            case "nota" when message.Text is { } text:
                SaveNote(tab, text);
                break;
        }
    }

    private void SaveNote(BrowserTab tab, string text)
    {
        _settings.Note = text.Length > HomeLayout.MaxNote ? text[..HomeLayout.MaxNote] : text;
        SaveSettings();

        var before = HomeVersion(tab);
        _homeVersion++;

        // La pestaña que escribe ya enseña el texto: se anota como al día para no repintarla mientras escribe.
        var script = $"{{const d=document.documentElement.dataset;if(d.v==='{before}')d.v='{HomeVersion(tab)}'}}";
        Run(async () => await tab.View.CoreWebView2.ExecuteScriptAsync(script));
    }

    private sealed record HomeMessage(
        [property: JsonPropertyName("larp")] string? Kind,
        [property: JsonPropertyName("op")] string? Op,
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("paso")] int Step,
        [property: JsonPropertyName("ids")] string?[]? Ids,
        [property: JsonPropertyName("texto")] string? Text);

    private void ShowHomeMenu()
    {
        RefreshChecks(_homeMenu.Items);
        _menuButton.Focus(); // Como en el menú principal: las teclas no deben quedarse en la página.
        _menuOwner = null;
        _homeMenu.Show(Cursor.Position, ToolStripDropDownDirection.AboveLeft);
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
        var blocks = Blocks.ToList();
        HomeLayout.Add(blocks, "clima"); // Si ya estaba, no cambia nada.
        ChangeHome(() =>
        {
            _settings.WeatherPlace = place;
            _settings.Home = blocks;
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
