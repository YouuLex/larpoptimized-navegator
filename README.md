# larpoptimized-navegator

nah, i'm optimized

Navegador ligero para Windows 10 y 11 (64 bits), pensado para PC de bajos recursos.
C#, WinForms y WebView2.

## Funciones (versión 0.9, candidata a v1)

- Pestañas con icono, sonido y silencio; barra de direcciones con aviso de conexión no segura.
- Con muchas pestañas: la barra se desplaza con la rueda, hay buscador de pestañas (Ctrl+Shift+A), "Cerrar las demás" con clic derecho y Ctrl+1 a Ctrl+9.
- Página de inicio con buscador, favoritos y recientes. Buscador a elegir: Google, Bing, Brave o DuckDuckGo.
- Bloqueador de anuncios y rastreadores (escudo). No bloquea los anuncios de video de YouTube.
- Traducir página (Google Translate; solo páginas públicas, la dirección se envía a Google).
- Suspensión de pestañas inactivas y modo ahorro.
- Favoritos, historial, descargas, contraseñas, zoom, imprimir, pantalla completa y temas.
- Instalador (añade Microsoft Edge WebView2 si falta) y actualización desde el menú (requiere que el repositorio sea público).
- Restaurar la sesión anterior, a mano o al abrir; las pestañas recuperadas cargan cuando se abren.
- Aceleración de video configurable en Menú → Ajustes.

Atajos: Ctrl+T, Ctrl+W, Ctrl+Shift+T, Ctrl+Tab, Ctrl+L, Ctrl+D, Ctrl+H, Ctrl+Shift+O, Ctrl+J,
Alt+F (menú), Alt+Inicio, F11.

Los datos se guardan sin cifrar en `%LOCALAPPDATA%\LarpOptimized` (las contraseñas las cifra el motor).

## Publicar una versión estable

Al pasar el código a `main`, GitHub Actions publica `v1.0.N`. Es la única que se ofrece como actualización.

## Descargar

En **Releases**, la de número `prueba-N` más alto: `LarpOptimized-Setup.exe` (instalador) o `LarpOptimized.exe` (sin instalar).

Para probar la suspensión sin esperar: `LarpOptimized.exe --suspender-segundos=20`
