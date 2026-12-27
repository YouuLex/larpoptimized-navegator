# larpoptimized-navegator

nah, i'm optimized

Navegador ligero para Windows 10 y 11 (64 bits), pensado para PC de bajos recursos.
C#, WinForms y WebView2.

## Versión 0.1

- Pestañas, barra de direcciones (con búsqueda en DuckDuckGo), atrás, adelante y recargar.
- Suspensión de pestañas inactivas tras 5 minutos. Las suspendidas muestran `zZ`.
- Atajos: Ctrl+T (nueva), Ctrl+W (cerrar), Ctrl+L (barra de direcciones). Clic central cierra una pestaña.

Pendiente: historial, favoritos, gestión de descargas, contraseñas, bloqueo de anuncios,
modo ahorro y video a pantalla completa.

## Descargar

- Compilación de prueba: pestaña **Actions** → última ejecución → artefacto `LarpOptimized-win-x64`.
- Versiones publicadas: **Releases** (se crean al subir una etiqueta `v*`).

Para probar la suspensión sin esperar: `LarpOptimized.exe --suspender-segundos=20`
