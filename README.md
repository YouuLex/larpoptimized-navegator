# larpoptimized-navegator

nah, i'm optimized

Navegador ligero para Windows 10 y 11 (64 bits), pensado para PC de bajos recursos.
C#, WinForms y WebView2.

## Versión 0.6

- El logo de la ventana y de la página de inicio cambia de color con el tema.
- Instalador con acceso directo en el escritorio y en el menú Inicio.
- Actualización desde el menú (requiere que el repositorio sea público).
- Página de inicio con buscador, favoritos y sitios recientes.
- Temas de color (Menú → Tema): Claro, Oscuro, Océano, Bosque, Morado y Atardecer.
- Pestañas con icono y botón de cerrar, barra de direcciones (busca en DuckDuckGo), atrás, adelante, recargar/detener.
- Suspensión de pestañas inactivas tras 5 minutos (o desde el menú). Las suspendidas muestran `zZ`. No se suspenden las que tienen un vídeo o audio empezado.
- Favoritos, historial (últimas 1000 páginas), descargas, guardado de contraseñas, borrar datos y pantalla completa.
- Atajos: Ctrl+T, Ctrl+W, Ctrl+Shift+T, Ctrl+Tab, Ctrl+L, Ctrl+D, Ctrl+H, Ctrl+Shift+O, Ctrl+J, F11.

Historial y favoritos se guardan sin cifrar en `%LOCALAPPDATA%\LarpOptimized`.

Pendiente: bloqueo de anuncios, modo ahorro, sugerencias al escribir y gestor de contraseñas guardadas.

## Descargar

En **Releases**, la de número `prueba-N` más alto: `LarpOptimized-Setup.exe` (instalador) o `LarpOptimized.exe` (sin instalar).

Para probar la suspensión sin esperar: `LarpOptimized.exe --suspender-segundos=20`
