using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Web.WebView2.Core;

namespace LarpOptimized;

// Página de inicio: contenido, personalización, logos y clima.
internal sealed partial class MainForm
{
    private readonly SiteIcons _icons = new(Errors.Folder);
    // Solo la página de inicio propia la lleva: así ninguna otra puede hacerse pasar por ella.
    private readonly string _homeKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    private int _homeVersion; // Cambia al personalizar; así se sabe qué pestañas quedaron atrás.
    private WeatherNow? _weather;
    private DateTime _weatherDue;
    private bool _weatherBusy;

    // La página de inicio es "about:blank" al crearla y "data:" al volver con Atrás.
    private static bool IsHomeAddress(string url) =>
        url == "about:blank" || url.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase);

    private static bool IsShowingHome(BrowserTab tab) =>
        tab is { IsHome: true, IsClosed: false, View.CoreWebView2: { } core } && IsHomeAddress(core.Source);

    private List<HomeWidget> Widgets
    {
        get
        {
            if (_settings.Widgets is { } saved) return saved;

            // La primera vez, o viniendo de una versión que guardaba bloques.
            var widgets = _settings.Home is { } blocks
                ? HomeLayout.FromBlocks(blocks, _settings.Note)
                : HomeLayout.Default(
                    _settings.HomeClock, _settings.HomeWeather && _settings.WeatherPlace is not null,
                    _settings.HomeFavorites, _settings.HomeRecent);
            if (widgets.Any(w => w.Kind == "nota")) _settings.Note = ""; // Ya está dentro del widget.
            return _settings.Widgets = widgets;
        }
    }

    private bool HasWidget(string kind) => Widgets.Any(w => w.Kind == kind);

    // Cambia con cada ajuste, cada día (calendario) y al entrar o salir de personalizar.
    private string HomeVersion(BrowserTab tab) =>
        $"{_homeVersion}.{DateTime.Today:yyyyMMdd}.{(tab.EditingHome ? 1 : 0)}";

    // Condición de JavaScript: se comprueba dentro de la página, para no escribir nunca en una web.
    private string IsHomeScript =>
        "((location.protocol==='about:'||location.protocol==='data:')"
        + $"&&document.querySelector('meta[name=larp]')?.content==='{_homeKey}')";

    private string HomeHtml(BrowserTab tab)
    {
        var place = _settings.WeatherPlace;
        var weather = place is not null && HasWidget("clima")
            ? _weather ?? new WeatherNow("⏳", "…", $"Consultando el clima · {place.Name}")
            : null;
        var selected = tab.SelectWidget;
        tab.SelectWidget = null;

        return HomePage.Build(new HomeView(
            _theme,
            _settings.SearchEngine,
            _settings.BlockAds ? _settings.BlockedTotal : 0,
            _store?.Favorites ?? [],
            _store?.History ?? [],
            _icons.DataUri,
            _settings.Background,
            Backgrounds.Css(_settings.Background, _folder),
            Backgrounds.HasImage(_folder),
            Widgets,
            tab.EditingHome,
            selected,
            CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('h'),
            weather,
            place?.Name,
            UsesFahrenheit,
            Color.FromArgb(255, Color.FromArgb(_settings.CustomColor)),
            DateTime.Today,
            HomeVersion(tab),
            _homeKey));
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
        try
        {
            var shown = await core.ExecuteScriptAsync("document.documentElement.dataset.v");
            if (tab.IsClosed) return;

            if (shown != $"\"{HomeVersion(tab)}\"")
            {
                var html = JsonSerializer.Serialize(HomeHtml(tab));
                // Al reescribirla no debe saltar arriba del todo.
                await core.ExecuteScriptAsync(
                    $"if({IsHomeScript}){{const y=scrollY;document.open();document.write({html});document.close();scrollTo(0,y)}}");
            }

            if (tab.IsClosed) return;

            await core.ExecuteScriptAsync(
                $"if({IsHomeScript}){{document.documentElement.style.cssText='{HomePage.Variables(_theme)}'}}");
            await PushWeatherAsync(core);
            await PushImagesAsync(core);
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
            $"if({IsHomeScript}){{const v={values};['clima-icono','clima-grados','clima-detalle']"
            + ".forEach((id,i)=>{const e=document.getElementById(id);if(e)e.textContent=v[i]})}");
    }

    // Las fotos se mandan después de pintar, y solo las que la página todavía no tiene.
    private async Task PushImagesAsync(CoreWebView2 core)
    {
        var missing = await core.ExecuteScriptAsync(
            $"{IsHomeScript}?[...document.querySelectorAll('img[data-foto]:not([src])')].map(i=>i.dataset.foto):[]");
        var photos = new Dictionary<string, string>();
        foreach (var name in JsonSerializer.Deserialize<string[]>(missing) ?? [])
        {
            if (WidgetImages.DataUri(_folder, name) is { } data) photos[name] = data;
        }

        if (photos.Count == 0) return;

        await core.ExecuteScriptAsync(
            $"if({IsHomeScript}){{const f={JsonSerializer.Serialize(photos)};"
            + "window.larpFotos=Object.assign(window.larpFotos||{},f);"
            + "document.querySelectorAll('img[data-foto]').forEach(i=>{if(f[i.dataset.foto])i.src=f[i.dataset.foto]})}");
    }

    // Se consulta como mucho cada media hora, y solo con una página de inicio a la vista.
    private async Task RefreshWeatherAsync()
    {
        if (_settings.WeatherPlace is not { } place || !HasWidget("clima")) return;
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

    private void ChangeHome(Action change)
    {
        change();
        SaveSettings();
        if (_settings.Theme == Theme.FromBackground) ApplyTheme(CurrentTheme()); // Sigue al fondo nuevo.
        RefreshHome();
    }

    // Aplica un cambio a los widgets; solo se guarda si cambió algo.
    private void ChangeWidgets(Func<List<HomeWidget>, bool> change)
    {
        var widgets = Widgets.ToList();
        if (!change(widgets)) return;

        ChangeHome(() => _settings.Widgets = widgets);
    }

    private void EditWidget(string? id, Func<HomeWidget, HomeWidget> edit) => ChangeWidgets(widgets =>
    {
        var index = widgets.FindIndex(w => w.Id == id);
        if (index < 0) return false;

        var changed = edit(widgets[index]);
        if (changed == widgets[index]) return false;

        widgets[index] = changed;
        return true;
    });

    private void AddWidget(BrowserTab tab, string? kind, int? x, int? y)
    {
        // El clima necesita una ciudad: al elegirla se añade el widget.
        if (kind == "clima" && _settings.WeatherPlace is null)
        {
            ChooseCity();
            return;
        }

        (string Name, Size Size)? photo = null;
        if (kind == "imagen" && (photo = PickWidgetImage()) is null) return;

        // Después del diálogo: mientras estaba abierto pudo guardarse algo más.
        var widgets = Widgets.ToList();
        if (HomeLayout.Add(widgets, kind, x, y, photo is { } p ? CellsFor(p.Size) : null) is not { } added)
        {
            if (photo is { } unused) WidgetImages.Delete(_folder, unused.Name);
            return;
        }

        var index = widgets.IndexOf(added);
        if (photo is { } chosen)
        {
            widgets[index] = added with { Image = chosen.Name };
        }
        else if (kind == "nota" && _settings.Note.Length > 0)
        {
            widgets[index] = added with { Text = _settings.Note };
            _settings.Note = "";
        }

        tab.SelectWidget = added.Id;
        ChangeHome(() => _settings.Widgets = widgets);
    }

    // Celdas que mejor le van a la forma de la imagen.
    private static Size CellsFor(Size image) => ((double)image.Width / image.Height) switch
    {
        > 1.4 => new Size(4, 3),
        < 0.75 => new Size(2, 4),
        _ => new Size(3, 3),
    };

    private void RemoveWidget(string? id)
    {
        var widget = Widgets.Find(w => w.Id == id);
        if (widget is null) return;

        if (widget.Kind == "nota" && widget.Text.Trim().Length > 0
            && MessageBox.Show(this, "La nota tiene texto y se borrará. ¿Quitarla?", "LarpOptimized",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            return;
        }

        ChangeWidgets(widgets => widgets.RemoveAll(w => w.Id == id) > 0);
        WidgetImages.Delete(_folder, widget.Image);
    }

    private void ChangeWidgetImage(string? id)
    {
        if (!Widgets.Any(w => w.Id == id && w.Kind == "imagen") || PickWidgetImage() is not { } photo) return;

        var old = Widgets.Find(w => w.Id == id)?.Image;
        EditWidget(id, w => w with { Image = photo.Name });
        WidgetImages.Delete(_folder, old);
    }

    private void SaveLink(string? id, string? name, string? address)
    {
        if (HomeLayout.WebAddress(address) is not { } url)
        {
            MessageBox.Show(this, "Escribe la dirección de una página web, por ejemplo youtube.com", "LarpOptimized");
            return;
        }

        var label = HomeLayout.Cut(name?.Trim(), HomeLayout.MaxName);
        EditWidget(id, w => w.Kind == "enlace" ? w with { Url = url, Text = label } : w);
    }

    private void CustomizeHome()
    {
        if (_active is not { } tab) return;

        if (!IsShowingHome(tab))
        {
            tab.OrganizeNext = true; // Al terminar de cargar la página de inicio.
            ShowHome(tab);
            return;
        }

        tab.EditingHome = true;
        Run(() => SyncHomeAsync(tab));
    }

    // Lo que pide la página de inicio al personalizarla o al escribir una nota.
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

        if (message is not { Kind: "inicio" } || message.Key != _homeKey) return;

        // Fuera del evento del motor: redibujar o abrir un diálogo dentro de él no es seguro.
        BeginInvoke(() => { if (!tab.IsClosed) HandleHome(tab, message); });
    }

    private void HandleHome(BrowserTab tab, HomeMessage message)
    {
        switch (message.Op)
        {
            case "organizar":
                tab.EditingHome = !tab.EditingHome;
                Run(() => SyncHomeAsync(tab));
                break;
            case "disposicion" when message.Items is { Length: <= 64 } places:
                ChangeWidgets(widgets => HomeLayout.Arrange(widgets, places, message.Id));
                break;
            case "poner":
                AddWidget(tab, message.Type, message.X, message.Y);
                break;
            case "quitar":
                RemoveWidget(message.Id);
                break;
            case "forma" when HomeLayout.Shapes.Any(s => s.Id == message.Value):
                EditWidget(message.Id, w => w with { Shape = message.Value! });
                break;
            case "relleno" when HomeLayout.Fills.Any(f => f.Id == message.Value):
                EditWidget(message.Id, w => w with { Fill = message.Value! });
                break;
            case "texto" when message.Text is { } text:
                SaveNote(tab, message.Id, text);
                break;
            case "imagen":
                ChangeWidgetImage(message.Id);
                break;
            case "enlace":
                SaveLink(message.Id, message.Text, message.Url);
                break;
            case "tema" when message.Value == Theme.FromBackground || Theme.All.Any(t => t.Name == message.Value):
                ChooseTheme(message.Value!);
                break;
            case "color" when ParseColor(message.Value) is { } color:
                _settings.CustomColor = color.ToArgb();
                ChooseTheme(message.Dark ? Theme.OwnDark : Theme.OwnLight);
                break;
            case "fondo" when message.Value == Backgrounds.Custom:
                UseOwnImage();
                break;
            case "fondo" when message.Value == Backgrounds.None || Backgrounds.Gradients.ContainsKey(message.Value ?? ""):
                ChangeHome(() => _settings.Background = message.Value!);
                break;
            case "elegirfondo":
                ChooseImage();
                break;
            case "ciudad":
                ChooseCity();
                break;
            case "unidad":
                ToggleUnit();
                break;
            case "restablecer":
                ChangeHome(() => _settings.Widgets = HomeLayout.Reset(Widgets, _settings.WeatherPlace is not null));
                break;
        }
    }

    private static Color? ParseColor(string? value) =>
        value is { Length: 7 } && value[0] == '#'
            && int.TryParse(value.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb)
            ? Color.FromArgb(unchecked((int)0xFF000000) | rgb)
            : null;

    private void SaveNote(BrowserTab tab, string? id, string text)
    {
        var index = Widgets.FindIndex(w => w.Id == id && w.Kind == "nota");
        if (index < 0) return;

        Widgets[index] = Widgets[index] with { Text = HomeLayout.Cut(text, HomeLayout.MaxNote) };
        SaveSettings();

        var before = HomeVersion(tab);
        _homeVersion++;

        // La pestaña que escribe ya enseña el texto: se anota como al día para no repintarla mientras escribe.
        var script = $"{{const d=document.documentElement.dataset;if(d.v==='{before}')d.v='{HomeVersion(tab)}'}}";
        Run(async () => await tab.View.CoreWebView2.ExecuteScriptAsync(script));
    }

    private sealed record HomeMessage(
        [property: JsonPropertyName("larp")] string? Kind,
        [property: JsonPropertyName("clave")] string? Key,
        [property: JsonPropertyName("op")] string? Op,
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("tipo")] string? Type,
        [property: JsonPropertyName("valor")] string? Value,
        [property: JsonPropertyName("texto")] string? Text,
        [property: JsonPropertyName("url")] string? Url,
        [property: JsonPropertyName("oscuro")] bool Dark,
        [property: JsonPropertyName("x")] int? X,
        [property: JsonPropertyName("y")] int? Y,
        [property: JsonPropertyName("items")] Placement?[]? Items);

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
        var widgets = Widgets.ToList();
        var added = HomeLayout.Add(widgets, "clima"); // Si ya estaba, no cambia nada.
        if (added is not null && _active is { EditingHome: true } tab) tab.SelectWidget = added.Id;
        ChangeHome(() =>
        {
            _settings.WeatherPlace = place;
            _settings.Widgets = widgets;
        });
    }

    private void UseOwnImage()
    {
        if (Backgrounds.HasImage(_folder)) ChangeHome(() => _settings.Background = Backgrounds.Custom);
        else ChooseImage();
    }

    private const string ImageFilter = "Imágenes (JPG, PNG, BMP, GIF)|*.jpg;*.jpeg;*.png;*.bmp;*.gif";

    private void ChooseImage()
    {
        using var dialog = new OpenFileDialog { Title = "Imagen de fondo", Filter = ImageFilter };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        var width = Math.Clamp(Screen.FromControl(this).Bounds.Width, 1024, 1920);
        if (!TryImage(() => Backgrounds.Import(dialog.FileName, _folder, width))) return;

        ChangeHome(() => _settings.Background = Backgrounds.Custom);
    }

    // Pide una imagen y guarda una copia reducida. Devuelve null si se cancela o no se puede abrir.
    private (string Name, Size Size)? PickWidgetImage()
    {
        using var dialog = new OpenFileDialog { Title = "Imagen para el widget", Filter = ImageFilter };
        if (dialog.ShowDialog(this) != DialogResult.OK) return null;

        (string Name, Size Size) photo = default;
        return TryImage(() => photo = WidgetImages.Import(dialog.FileName, _folder)) ? photo : null;
    }

    private bool TryImage(Action import)
    {
        try
        {
            UseWaitCursor = true;
            import();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
            or OutOfMemoryException or ExternalException)
        {
            Errors.Log(ex);
            MessageBox.Show(this, "No se pudo abrir esa imagen. Prueba con un archivo JPG o PNG.", "LarpOptimized");
            return false;
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    // Solo se conservan los logos de sitios que siguen en el historial, en favoritos o en un acceso directo.
    private void TrimIcons()
    {
        if (_store is not { } store) return;

        _icons.Keep(store.History.Concat(store.Favorites).Select(e => e.Url)
            .Concat(Widgets.Where(w => w.Url.Length > 0).Select(w => w.Url)));
    }
}
