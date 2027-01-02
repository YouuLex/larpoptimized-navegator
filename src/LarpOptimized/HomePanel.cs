using System.Text;

namespace LarpOptimized;

// El panel lateral para personalizar la página de inicio. Solo se genera mientras se personaliza.
internal static partial class HomePage
{
    private static void AppendPanel(StringBuilder html, HomeView view)
    {
        html.Append("""<aside class="panel"><header>Personalizar<button type="button" class="principal" data-op="organizar">✓ Listo</button></header>""");

        // Una ficha de ajustes por widget; se ve la del que esté elegido.
        foreach (var widget in view.Widgets) AppendSettings(html, widget);

        html.Append("""<div class="pestanas"><button type="button" data-pestana="widgets">Widgets</button><button type="button" data-pestana="estilo">Colores y fondo</button></div>""");
        AppendGallery(html, view);
        AppendLook(html, view);
        html.Append("</aside>");
    }

    private static void AppendGallery(StringBuilder html, HomeView view)
    {
        html.Append("""<div data-seccion="widgets"><p>Arrastra uno a la página, o haz clic para añadirlo.</p><div class="galeria">""");
        foreach (var kind in HomeLayout.Kinds)
        {
            var used = !kind.Many && view.Widgets.Any(w => w.Kind == kind.Id);
            html.Append($"""<button type="button" class="ficha" data-nuevo="{kind.Id}" data-w="{kind.W}" data-h="{kind.H}"{(used ? " disabled" : "")}><span>{kind.Icon}</span>{kind.Name}</button>""");
        }

        html.Append("""</div><p>En la página: arrastra para mover y estira desde la esquina de abajo.</p><button type="button" data-op="restablecer">Restablecer el diseño</button></div>""");
    }

    private static void AppendSettings(StringBuilder html, HomeWidget widget)
    {
        var kind = HomeLayout.Kind(widget.Kind)!;
        html.Append($"""<div class="ajuste" data-de="{widget.Id}" hidden><h4>{kind.Icon} {kind.Name}</h4>""");
        AppendStepper(html, "w", "Ancho", "Más estrecho", "Más ancho");
        AppendStepper(html, "h", "Alto", "Más bajo", "Más alto");

        html.Append("""<div class="fila"><span>Forma</span>""");
        foreach (var (id, name) in HomeLayout.Shapes)
        {
            html.Append($"""<button type="button" class="forma" data-op="forma" data-id="{widget.Id}" data-valor="{id}" title="{name}" aria-label="Forma {name}" aria-pressed="{(widget.Shape == id ? "true" : "false")}"><i></i></button>""");
        }

        html.Append("</div>");
        if (widget.Kind != "buscador")
        {
            html.Append("""<div class="fila"><span>Fondo</span>""");
            foreach (var (id, name) in HomeLayout.Fills)
            {
                html.Append($"""<button type="button" data-op="relleno" data-id="{widget.Id}" data-valor="{id}" aria-pressed="{(widget.Fill == id ? "true" : "false")}">{name}</button>""");
            }

            html.Append("</div>");
        }

        switch (widget.Kind)
        {
            case "imagen":
                html.Append($"""<div class="fila"><button type="button" data-op="imagen" data-id="{widget.Id}">Cambiar la imagen…</button></div>""");
                break;
            case "enlace":
                html.Append($"""<input data-campo="texto" maxlength="{HomeLayout.MaxName}" placeholder="Nombre" aria-label="Nombre del acceso directo" value="{Encode(widget.Text)}"><input data-campo="url" placeholder="Dirección, por ejemplo youtube.com" aria-label="Dirección del acceso directo" value="{Encode(widget.Url)}" spellcheck="false"><div class="fila"><button type="button" class="principal" data-guardar>Guardar</button></div>""");
                break;
            case "clima":
                html.Append("""<div class="fila"><button type="button" data-op="ciudad">Cambiar la ciudad…</button></div>""");
                break;
        }

        html.Append($"""<div class="fila"><button type="button" class="quitar" data-op="quitar" data-id="{widget.Id}">Quitar de la página</button></div></div>""");
    }

    private static void AppendStepper(StringBuilder html, string side, string name, string less, string more) =>
        html.Append($"""<div class="fila"><span>{name}</span><button type="button" class="paso" data-medida="{side}" data-paso="-1" aria-label="{less}">−</button><output data-ver="{side}"></output><button type="button" class="paso" data-medida="{side}" data-paso="1" aria-label="{more}">+</button></div>""");

    private static void AppendLook(StringBuilder html, HomeView view)
    {
        html.Append("""<div data-seccion="estilo" hidden><h4>Tema</h4><div class="muestras">""");
        foreach (var theme in Theme.All)
        {
            html.Append($"""<button type="button" class="muestra" data-op="tema" data-valor="{theme.Name}" title="{theme.Name}" aria-label="Tema {theme.Name}" aria-pressed="{(view.Theme.Name == theme.Name ? "true" : "false")}" style="background:linear-gradient(135deg,{Hex(theme.Toolbar)} 55%,{Hex(theme.Logo)} 55%)"></button>""");
        }

        var ownDark = view.Theme.Name == Theme.OwnDark ? " checked" : "";
        var fromBackground = view.Theme.Name == Theme.FromBackground ? "true" : "false";
        var unavailable = view.Background is null ? " disabled" : "";
        html.Append($"""</div><div class="fila"><label>Mi color <input type="color" id="color" value="{Hex(view.OwnColor)}"></label><label><input type="checkbox" id="oscuro"{ownDark}> oscuro</label></div>""");
        html.Append($"""<button type="button" data-op="tema" data-valor="{Theme.FromBackground}" aria-pressed="{fromBackground}"{unavailable}>{Theme.FromBackground}</button>""");

        html.Append("""<h4>Fondo de la página</h4><div class="fondos">""");
        AppendBackground(html, view, Backgrounds.None, "var(--top)");
        foreach (var (name, gradient) in Backgrounds.Gradients) AppendBackground(html, view, name, gradient);
        if (view.HasPhoto) AppendBackground(html, view, Backgrounds.Custom, "#555");
        html.Append("""</div><button type="button" data-op="elegirfondo">Elegir una foto…</button>""");

        html.Append($"""<h4>Clima</h4><div class="fila"><button type="button" data-op="ciudad">{(view.City is { } city ? $"Ciudad: {Encode(city)}" : "Elegir ciudad…")}</button><button type="button" data-op="unidad">Usar °{(view.Fahrenheit ? "C" : "F")}</button></div></div>""");
    }

    private static void AppendBackground(StringBuilder html, HomeView view, string name, string css) =>
        html.Append($"""<button type="button" class="vista" data-op="fondo" data-valor="{name}" aria-pressed="{(view.BackgroundName == name ? "true" : "false")}" style="background:{css}">{name}</button>""");
}
