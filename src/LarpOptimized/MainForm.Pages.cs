using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace LarpOptimized;

// Estado de la traducción de una pestaña.
internal sealed class PageTranslation(string language, string site)
{
    public string Language { get; } = language;
    public string Site { get; } = site;
    public bool Busy { get; set; }
    public bool Applied { get; set; }
    public bool Stopped { get; set; }
}

// Lo que se hace dentro de las páginas: anuncios de YouTube y traducción.
internal sealed partial class MainForm
{
    private readonly System.Windows.Forms.Timer _translateTimer = new() { Interval = 1500 };

    // Pone o quita en la pestaña el código que evita los anuncios de vídeo.
    private async Task ProtectVideoAsync(BrowserTab tab)
    {
        if (tab.View.CoreWebView2 is not { } core) return;

        try
        {
            if (!IsBlocking("youtube.com"))
            {
                if (tab.VideoScript is { Length: > 0 } old) core.RemoveScriptToExecuteOnDocumentCreated(old);
                tab.VideoScript = null;
                return;
            }

            if (tab.VideoScript is not null) return;

            tab.VideoScript = ""; // Pendiente: evita registrarlo dos veces.
            var id = await core.AddScriptToExecuteOnDocumentCreatedAsync(Scripts.YouTube);
            if (tab.VideoScript == "") tab.VideoScript = id;
            else core.RemoveScriptToExecuteOnDocumentCreated(id);
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            if (tab.VideoScript == "") tab.VideoScript = null; // Se reintenta al volver a la pestaña.
            if (!tab.IsClosed) Errors.Log(ex);
        }
    }

    // Tras cambiar el bloqueador: se actualiza cada pestaña y se recarga la que se está viendo.
    private async Task ReprotectAsync()
    {
        foreach (var tab in _tabs.ToList()) await ProtectVideoAsync(tab);

        Core?.Reload();
    }

    private void Translate(string language)
    {
        if (_active is { } tab) Run(() => TranslateAsync(tab, language));
    }

    private async Task TranslateAsync(BrowserTab tab, string language)
    {
        if (tab.View.CoreWebView2 is not { } core || !IsWeb(core.Source)) return;

        var state = new PageTranslation(language, AdBlocker.Site(new Uri(core.Source).Host));
        tab.Translation = state;
        if (tab == _active) UpdateToolbar();

        try
        {
            await core.ExecuteScriptAsync("window.__larpTranslate?.restore()");
            await core.ExecuteScriptAsync(Scripts.Translate);
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            Errors.Log(ex);
            tab.Translation = null;
            return;
        }

        _translateTimer.Start();
        await PumpTranslationAsync(tab, state);
    }

    // Traduce por lotes lo que la página tenga pendiente.
    private async Task PumpTranslationAsync(BrowserTab tab, PageTranslation state)
    {
        if (state.Busy || state.Stopped || tab.View.CoreWebView2 is not { } core) return;

        state.Busy = true;
        try
        {
            while (tab.Translation == state && !tab.IsClosed)
            {
                var json = await core.ExecuteScriptAsync("window.__larpTranslate?.next() ?? []");
                // Lo devuelve la página: puede traer huecos.
                var texts = JsonSerializer.Deserialize<string?[]?[]>(json)
                    ?.Select(group => group?.Select(part => part ?? "").ToArray() ?? []).ToArray();
                if (texts is not { Length: > 0 }) break;

                var translated = await Translator.TranslateAsync(texts, state.Language, _closing.Token);
                if (tab.Translation != state || tab.IsClosed) break;

                await core.ExecuteScriptAsync(
                    $"window.__larpTranslate?.apply({JsonSerializer.Serialize(translated)})");
                state.Applied = true;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException
            or InvalidOperationException or COMException)
        {
            state.Stopped = true;
            if (_closing.IsCancellationRequested || tab.IsClosed || tab.Translation != state) return;

            Errors.Log(ex);
            if (state.Applied) return; // Se queda lo que ya se tradujo.

            // No se pudo traducir nada: se usa el traductor web.
            tab.Translation = null;
            core.Navigate(Translator.Url(core.Source, state.Language));
        }
        finally
        {
            state.Busy = false;
        }
    }

    private void OnTranslateTimer()
    {
        if (_active is { Translation: { } state } tab) Run(() => PumpTranslationAsync(tab, state));
        else if (_tabs.All(t => t.Translation is null)) _translateTimer.Stop();
    }

    // Al seguir un enlace del mismo sitio, la página nueva también se traduce.
    private void ContinueTranslation(BrowserTab tab, CoreWebView2 core)
    {
        if (tab.Translation is not { } previous) return;

        tab.Translation = null;
        if (IsWeb(core.Source) && AdBlocker.Site(new Uri(core.Source).Host) == previous.Site)
        {
            Run(() => TranslateAsync(tab, previous.Language));
        }
        else if (tab == _active)
        {
            UpdateToolbar();
        }
    }

    private void ShowOriginal()
    {
        if (_active is not { } tab || tab.View.CoreWebView2 is not { } core) return;

        if (tab.Translation is not null)
        {
            tab.Translation = null;
            Run(() => core.ExecuteScriptAsync("window.__larpTranslate?.restore()"));
            UpdateToolbar();
        }
        else if (Translator.IsTranslated(core.Source))
        {
            Navigate(Translator.Original(core.Source));
        }
    }
}
