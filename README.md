# larpoptimized-navegator

nah, i'm optimized

Navegador ligero para Windows 10 y 11 (64 bits), pensado para PC de bajos recursos.
C#, WinForms y WebView2.

## Funciones (versión 0.9, candidata a v1)

- Pestañas con icono, sonido y silencio; barra de direcciones con aviso de conexión no segura.
- Con muchas pestañas: se encogen hasta quedar solo con el icono para verse todas (la rueda desplaza solo si ni así caben). Hay buscador de pestañas (Ctrl+Shift+A), "Cerrar las demás" con clic derecho y Ctrl+1 a Ctrl+9.
- Página de inicio con buscador, favoritos y recientes. Buscador a elegir: Google, Bing, Brave o DuckDuckGo.
- La página de inicio se personaliza (botón "Personalizar"): logos de los sitios, reloj y fecha, clima y
  fondo (de color o una imagen tuya). El clima es de [Open-Meteo.com](https://open-meteo.com/) (datos CC BY 4.0;
  su servicio gratuito es solo para uso no comercial). Está apagado hasta que elijas una ciudad.
- Bloqueador de anuncios y rastreadores (escudo), con excepciones por sitio.
- Anuncios de video de YouTube: se quitan de los datos del reproductor y, si alguno se cuela, se adelanta.
  YouTube cambia a menudo, así que puede dejar de funcionar, y sus condiciones no permiten bloqueadores.
- Traducir página sin salir de ella. El texto visible (también en sitios con sesión iniciada) se envía a Google,
  por un servicio gratuito sin documentación oficial; si falla, se abre el traductor web de Google.
  No traduce imágenes, marcos de otros sitios ni lo que escribes.
- Suspensión de pestañas inactivas y modo ahorro.
- Favoritos, historial, descargas, zoom, imprimir, pantalla completa y temas.
- Contraseñas: pregunta antes de guardar, rellena sola y se administran desde Menú → Contraseñas (llave en la
  barra de direcciones). Solo en páginas `https` y en formularios de la página principal, no dentro de marcos.
- Sugerencias al escribir en la barra, sacadas del historial y los favoritos (flechas y Enter, o clic).
- Modo ahorro automático en equipos con 4 GB de RAM o menos.
- Puede ser el navegador predeterminado (Menú → Ajustes, con la versión instalada) y abre enlaces y archivos HTML.
- Instalador (añade Microsoft Edge WebView2 si falta) y actualización desde el menú (requiere que el repositorio sea público).
- Restaurar la sesión anterior, a mano o al abrir; las pestañas recuperadas cargan cuando se abren.
- Aceleración de video configurable en Menú → Ajustes.

Atajos: Ctrl+T, Ctrl+W, Ctrl+Shift+T, Ctrl+Tab, Ctrl+L, Ctrl+D, Ctrl+H, Ctrl+Shift+O, Ctrl+J,
Alt+F (menú), Alt+Inicio, F11.

Los datos se guardan en `%LOCALAPPDATA%\LarpOptimized`. Las contraseñas van cifradas con Windows (DPAPI,
ligadas a tu cuenta) en `claves.dat`; el historial, los favoritos y la sesión no van cifrados.

## Publicar una versión estable

Al pasar el código a `main`, GitHub Actions publica `v1.0.N`. Es la única que se ofrece como actualización.

## Descargar

En **Releases**, la de número `prueba-N` más alto: `LarpOptimized-Setup.exe` (instalador) o `LarpOptimized.exe` (sin instalar).

Para probar la suspensión sin esperar: `LarpOptimized.exe --suspender-segundos=20`
