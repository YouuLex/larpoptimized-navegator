namespace LarpOptimized;

// El estilo de la página de inicio. Los colores llegan como variables del tema.
internal static partial class HomePage
{
    private const string Style = """
        body { margin:0; min-height:100vh; font-family:'Segoe UI',sans-serif; color:var(--text);
               background:linear-gradient(180deg,var(--top) 40%,var(--bottom)) fixed; }
        main { max-width:980px; margin:0 auto; padding:18px 20px 64px; text-align:center; }

        /* Cuadrícula de 12 columnas: cada widget dice dónde está con --x, --y, --w y --h. */
        .rejilla { display:grid; grid-template-columns:repeat(12,minmax(0,1fr)); grid-auto-rows:56px; gap:10px; }
        .w, .hueco { grid-column:calc(var(--x) + 1) / span var(--w); grid-row:calc(var(--y) + 1) / span var(--h); }
        .w { position:relative; min-width:0; min-height:0; }
        .c { container-type:size; position:absolute; inset:0; box-sizing:border-box; overflow:hidden;
             display:flex; flex-direction:column; align-items:center; justify-content:center; }

        /* Formas y fondos de cada widget. */
        [data-forma=suave] > .c, [data-forma=suave] input[name=q] { border-radius:20px; }
        [data-forma=recta] > .c, [data-forma=recta] input[name=q] { border-radius:3px; }
        [data-forma=redonda] > .c, [data-forma=redonda] input[name=q] { border-radius:999px; }
        [data-forma=hoja] > .c, [data-forma=hoja] input[name=q] { border-radius:34px 6px; }
        [data-relleno=tarjeta] > .c { padding:6px 12px; background:var(--field); box-shadow:0 2px 14px #0000001f; }
        [data-relleno=color] > .c { padding:6px 12px; background:var(--logo); color:var(--mark); --muted:var(--mark); }
        [data-relleno=borde] > .c { padding:6px 12px; border:2px solid var(--logo); }
        [data-tipo=imagen] > .c { padding:0; }
        [data-tipo=buscador] > .c { overflow:visible; padding:0; }

        /* El contenido crece y encoge con el tamaño del widget. */
        .cifra { font-size:min(48cqh,15cqw); font-weight:300; line-height:1.15; white-space:nowrap; }
        .cifra i { font-style:normal; }
        .detalle { color:var(--muted); font-size:clamp(11px,min(13cqh,6cqw),18px); line-height:1.3; }
        @container (max-height:62px) { .secundario { display:none; } }
        .mes { font-weight:600; font-size:clamp(11px,min(8cqh,7cqw),20px); margin-bottom:2px; }
        .dias { display:grid; grid-template-columns:repeat(7,1fr); width:min(100%,130cqh); line-height:1.7;
                font-size:min(6.6cqh,5cqw); }
        .dias b { font-weight:600; color:var(--muted); }
        .dias i { font-style:normal; }
        .dias i.hoy { border-radius:1em; background:var(--logo); color:var(--mark); font-weight:600; }
        [data-relleno=color] .dias i.hoy { background:var(--mark); color:var(--logo); }

        .marca { display:flex; flex-direction:column; align-items:center; justify-content:center; gap:4px; }
        .marca svg { flex:none; width:min(58cqh,60cqw); height:min(58cqh,60cqw); }
        .marca h1 { margin:0; font-size:min(18cqh,11cqw); font-weight:600; letter-spacing:-.4px; line-height:1.2;
                    white-space:nowrap; }
        @container (min-aspect-ratio:2/1) {
          .marca { flex-direction:row; gap:3cqw; }
          .marca svg { width:min(62cqh,17cqw); height:min(62cqh,17cqw); }
          .marca h1 { font-size:min(34cqh,7cqw); }
        }
        .m-caja { fill:var(--logo); }
        .m-letra { stroke:var(--mark); }
        .m-flecha { stroke:var(--arrow); }
        [data-relleno=color] .m-caja { fill:var(--mark); }
        [data-relleno=color] .m-letra, [data-relleno=color] .m-flecha { stroke:var(--logo); }

        form { display:flex; align-items:center; width:100%; height:100%; margin:0; }
        input[name=q] { box-sizing:border-box; width:100%; height:min(100%,54px); padding:0 24px; font:15px 'Segoe UI';
                        border:1px solid color-mix(in srgb,var(--muted) 30%,transparent); outline:none;
                        background:var(--field); color:var(--text); box-shadow:0 2px 14px #0000001f; text-shadow:none; }
        input[name=q]:focus { border-color:var(--logo); box-shadow:0 0 0 3px color-mix(in srgb,var(--logo) 30%,transparent); }

        .sitios { display:flex; flex-direction:column; width:100%; height:100%; min-height:0; }
        h2 { margin:2px 0 4px; font-size:11px; font-weight:600; letter-spacing:1.2px; text-transform:uppercase;
             color:var(--muted); }
        nav { flex:1; min-height:0; overflow:auto; scrollbar-width:thin; display:flex; flex-wrap:wrap;
              justify-content:center; align-content:flex-start; gap:4px; }
        nav a { width:84px; padding:6px 3px 4px; border-radius:14px; text-decoration:none; color:var(--text);
                font-size:12px; overflow:hidden; white-space:nowrap; text-overflow:ellipsis; }
        nav a:hover { background:var(--field); }
        nav b, .acceso b { display:flex; align-items:center; justify-content:center; color:#fff; font-weight:600; }
        nav b { width:44px; height:44px; margin:0 auto 6px; border-radius:50%; font-size:18px; }
        b.logo { background:#fff; box-shadow:0 1px 6px #0000002e; }
        nav img { width:26px; height:26px; object-fit:contain; }

        textarea { box-sizing:border-box; width:100%; height:100%; resize:none; border:0; outline:none;
                   background:transparent; color:inherit; font-family:'Segoe UI'; line-height:1.4;
                   font-size:clamp(12px,min(9cqh,5cqw),18px); scrollbar-width:thin; }
        [data-tipo=imagen] img { display:block; width:100%; height:100%; object-fit:cover; }
        img[data-foto]:not([src]) { visibility:hidden; } /* La foto llega un instante después. */
        .acceso { display:flex; flex-direction:column; align-items:center; justify-content:center; gap:4px;
                  width:100%; height:100%; text-decoration:none; color:inherit; }
        .acceso b { flex:none; width:min(52cqh,56cqw); height:min(52cqh,56cqw); border-radius:28%;
                    font-size:min(28cqh,30cqw); }
        .acceso img { width:64%; height:64%; object-fit:contain; }
        .acceso span { max-width:100%; overflow:hidden; white-space:nowrap; text-overflow:ellipsis;
                       font-size:clamp(11px,min(13cqh,10cqw),17px); }

        .vacio { font-size:12px; color:var(--muted); padding:4px; }
        footer { margin-top:18px; font-size:12px; color:var(--muted); }
        footer strong { color:var(--text); }
        footer a { color:inherit; }
        .flotante { position:fixed; right:16px; bottom:14px; padding:9px 16px; border:0; border-radius:20px;
                    font:13px 'Segoe UI'; cursor:pointer; color:var(--text); background:var(--field);
                    box-shadow:0 1px 10px #0000003a; }

        /* Con fondo de pantalla, el texto va claro para que se lea. */
        body.fondo h2, body.fondo .vacio, body.fondo footer, body.fondo footer strong
            { color:#fff; text-shadow:0 1px 4px #000c; }
        body.fondo nav a { color:#fff; background:#0007; }
        body.fondo nav a:hover { background:#000a; }
        body.fondo [data-relleno=tarjeta] > .c { color:#fff; background:#0009; --muted:#e5e7eb; }
        body.fondo [data-relleno=nada] > .c, body.fondo [data-relleno=borde] > .c
            { color:#fff; --muted:#e5e7eb; text-shadow:0 1px 4px #000c; }

        /* Personalizando. */
        .editando main { margin-right:300px; padding-bottom:20px; }
        .editando .rejilla { background-image:radial-gradient(circle,color-mix(in srgb,var(--muted) 45%,transparent) 1.5px,transparent 2px);
            background-size:calc((100% + 10px) / 12) 66px; }
        .editando .w { cursor:grab; touch-action:none; user-select:none; }
        .editando .c { pointer-events:none; outline:1.5px dashed color-mix(in srgb,var(--logo) 60%,transparent);
                       outline-offset:2px; }
        .editando .w.elegido > .c { outline:3px solid var(--logo); }
        .x { position:absolute; top:-8px; right:-8px; z-index:2; width:22px; height:22px; padding:0; border:0;
             border-radius:50%; cursor:pointer; font:11px/22px 'Segoe UI'; color:#fff; background:#dc2626;
             box-shadow:0 1px 4px #0006; opacity:0; }
        .w:hover > .x, .w.elegido > .x, .x:focus-visible { opacity:1; }
        .estirar { position:absolute; right:-7px; bottom:-7px; z-index:2; width:24px; height:24px; cursor:nwse-resize; }
        .estirar::after { content:""; position:absolute; right:3px; bottom:3px; width:11px; height:11px;
                          border:solid var(--logo); border-width:0 4px 4px 0; border-radius:0 0 9px 0; }
        .w.arrastrado { z-index:5; cursor:grabbing; }
        .w.arrastrado > .c { opacity:.9; box-shadow:0 10px 28px #0005; }
        .hueco { border:2px dashed var(--logo); border-radius:18px; pointer-events:none;
                 background:color-mix(in srgb,var(--logo) 18%,transparent); }

        .panel { position:fixed; top:0; right:0; bottom:0; z-index:10; box-sizing:border-box; width:300px;
                 overflow:auto; scrollbar-width:thin; padding:14px; background:var(--field); color:var(--text);
                 box-shadow:-4px 0 24px #00000030; font-size:13px; user-select:none; }
        .panel header { display:flex; align-items:center; justify-content:space-between; margin-bottom:10px;
                        font-size:17px; font-weight:600; }
        .panel h4 { margin:14px 0 6px; font-size:11px; letter-spacing:1px; text-transform:uppercase; color:var(--muted); }
        .panel p { margin:8px 0; color:var(--muted); font-size:12px; }
        .panel button, .fantasma { border:0; border-radius:10px; padding:7px 11px; cursor:pointer; font:12px 'Segoe UI';
                 color:var(--text); background:color-mix(in srgb,var(--muted) 16%,var(--field)); }
        .panel button:hover { background:color-mix(in srgb,var(--muted) 30%,var(--field)); }
        .panel button:disabled { opacity:.4; cursor:default; }
        .panel button[aria-pressed=true] { box-shadow:0 0 0 2px var(--logo); }
        .panel button.principal, .panel button.activa { background:var(--logo); color:var(--mark); font-weight:600; }
        .pestanas { display:flex; gap:4px; margin:10px 0; }
        .pestanas button { flex:1; }
        .galeria { display:grid; grid-template-columns:1fr 1fr; gap:6px; }
        .panel .ficha, .fantasma { display:flex; flex-direction:column; align-items:center; gap:3px; padding:10px 4px;
                 cursor:grab; touch-action:none; }
        .ficha span, .fantasma span { font-size:22px; }
        .fantasma { position:fixed; z-index:20; width:110px; opacity:.9; pointer-events:none; box-shadow:0 8px 22px #0005; }
        .ajuste { margin-bottom:8px; padding:10px; border-radius:14px;
                  border:1px solid color-mix(in srgb,var(--logo) 55%,transparent); }
        .ajuste h4 { margin-top:0; }
        .fila { display:flex; flex-wrap:wrap; align-items:center; gap:5px; margin:7px 0; }
        .fila > span { width:46px; }
        .fila output { min-width:22px; text-align:center; font-weight:600; }
        .panel .paso { width:30px; padding:5px 0; }
        .panel .forma { width:34px; height:28px; padding:0; }
        .forma i { display:block; width:20px; height:14px; margin:auto; background:var(--logo); }
        .forma[data-valor=suave] i { border-radius:5px; }
        .forma[data-valor=redonda] i { border-radius:999px; }
        .forma[data-valor=hoja] i { border-radius:8px 1px; }
        .panel input[data-campo] { box-sizing:border-box; width:100%; margin:3px 0; padding:7px 10px; outline-color:var(--logo);
                 border:1px solid color-mix(in srgb,var(--muted) 35%,transparent); border-radius:9px;
                 background:var(--field); color:var(--text); font:12px 'Segoe UI'; }
        .panel .quitar { color:#dc2626; }
        .muestras { display:grid; grid-template-columns:repeat(6,1fr); gap:6px; margin-bottom:8px; }
        .panel .muestra { height:34px; padding:0; }
        .fondos { display:grid; grid-template-columns:repeat(3,1fr); gap:6px; margin-bottom:8px; }
        .panel .vista { height:52px; padding:2px; color:#fff; text-shadow:0 1px 3px #000; }
        .panel .vista[data-valor="Sin fondo"] { color:var(--text); text-shadow:none; box-shadow:inset 0 0 0 1px #8886; }
        .panel .vista[data-valor="Sin fondo"][aria-pressed=true] { box-shadow:0 0 0 2px var(--logo); }

        @media (max-width:760px) {
          .editando main { margin-right:0; padding-bottom:50vh; }
          .panel { top:auto; left:0; width:auto; height:46vh; }
        }
        /* Ventana estrecha: un widget debajo de otro. */
        @media (max-width:640px) { body:not(.editando) .w { grid-column:1 / -1; grid-row:span var(--h); } }
        """;
}
