# Instala el navegador, lo usa como una persona y guarda capturas en el registro.
$ErrorActionPreference = 'Stop'
$problems = @()

$setup = Start-Process publish\LarpOptimized-Setup.exe -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=$env:TEMP\setup.log" -Wait -PassThru
if ($setup.ExitCode) { throw "El instalador devolvió $($setup.ExitCode)" }
$exe = "$env:LOCALAPPDATA\Programs\LarpOptimized\LarpOptimized.exe"
if (!(Test-Path $exe)) { throw 'No se instaló el programa' }
if (!(Test-Path (Join-Path ([Environment]::GetFolderPath('Desktop')) 'LarpOptimized.lnk'))) { throw 'Falta el acceso directo del escritorio' }
$webview = Select-String -Path "$env:TEMP\setup.log" -Pattern 'Webview2Setup'
if ($webview) { $problems += 'El instalador ejecutó WebView2 en un equipo que ya lo tiene'; $webview | ForEach-Object Line }
else { Write-Host 'E2E OK: el instalador detecta que WebView2 ya está' }

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type 'using System; using System.Runtime.InteropServices; public static class Win { [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr w, int c); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w); [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y); [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int x, int y, int data, IntPtr extra); [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr w); [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr w); [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr w, int[] r); }'

function Shot($number) {
    $area = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bitmap = New-Object System.Drawing.Bitmap $area.Width, $area.Height
    [System.Drawing.Graphics]::FromImage($bitmap).CopyFromScreen($area.Location, [System.Drawing.Point]::Empty, $area.Size)
    $memory = New-Object System.IO.MemoryStream
    $bitmap.Save($memory, [System.Drawing.Imaging.ImageFormat]::Jpeg)
    $text = [Convert]::ToBase64String($memory.ToArray())
    for ($i = 0; $i -lt $text.Length; $i += 4000) { Write-Host "SHOT${number}:$($text.Substring($i, [Math]::Min(4000, $text.Length - $i)))" }
}

# Memoria privada, la misma cifra que muestra el Administrador de tareas.
function Memory {
    $ids = Get-CimInstance Win32_Process | Where-Object { $_.Name -eq 'LarpOptimized.exe' -or ($_.Name -eq 'msedgewebview2.exe' -and $_.CommandLine -like '*LarpOptimized*') } | ForEach-Object ProcessId
    $bytes = Get-CimInstance Win32_PerfFormattedData_PerfProc_Process | Where-Object { $ids -contains $_.IDProcess } | Measure-Object WorkingSetPrivate -Sum
    [Math]::Round($bytes.Sum / 1MB)
}

function TypeKeys($text, $wait) {
    [Win]::SetForegroundWindow($app.MainWindowHandle) | Out-Null
    [System.Windows.Forms.SendKeys]::SendWait($text)
    Start-Sleep -Seconds $wait
}

# Ratón y comprobaciones para la barra de pestañas.
function Click($x, $down = 2, $up = 4) {
    [Win]::SetCursorPos($x, 22) | Out-Null
    Start-Sleep -Milliseconds 300
    [Win]::mouse_event($down, 0, 0, 0, [IntPtr]::Zero)
    [Win]::mouse_event($up, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Seconds 2
}

function TabCount { [int](node -e "fetch('http://127.0.0.1:9222/json').then(r=>r.json()).then(t=>console.log(t.filter(x=>x.type==='page').length))") }

function Check($name, $ok, $detail) {
    if ($ok) { Write-Host "E2E OK: $name" }
    else { Write-Host "E2E FALLO: $name ($detail)"; $script:problems += $name }
}

function CheckTitle($name, $part) {
    $app.Refresh()
    Check $name ($app.MainWindowTitle -like "*$part*") $app.MainWindowTitle
}

# El equipo de pruebas corre como administrador: el motor ignora las variables de entorno y solo acepta esta clave.
$policy = 'HKLM:\Software\Policies\Microsoft\Edge\WebView2\AdditionalBrowserArguments'
New-Item $policy -Force | Out-Null
foreach ($name in 'LarpOptimized.exe', '*') {
    New-ItemProperty $policy -Name $name -Value '--remote-debugging-port=9222 --remote-allow-origins=*' -PropertyType String -Force | Out-Null
}
$app = Start-Process $exe -ArgumentList '--suspender-segundos=15' -PassThru
Start-Sleep -Seconds 20
$app.Refresh()
if ($app.HasExited) { throw 'El navegador se cerró solo al arrancar' }
[Win]::ShowWindow($app.MainWindowHandle, 3) | Out-Null

$lines = Get-CimInstance Win32_Process -Filter "Name='msedgewebview2.exe'" | ForEach-Object CommandLine
if ($lines -like '*--disable-direct-composition-video-overlays*') { Write-Host 'E2E OK: ajuste de video aplicado al motor' }
else { $problems += 'El motor no recibió el ajuste de video' }

node tests/e2e.mjs
if ($LASTEXITCODE) { $problems += 'Fallaron las pruebas de la página' }
Shot 1

TypeKeys '^t' 3
Shot 2
TypeKeys 'es.wikipedia.org{ENTER}' 8
TypeKeys '^t' 3
TypeKeys 'github.com{ENTER}' 6
$before = Memory
Start-Sleep -Seconds 30
$after = Memory
Write-Host "E2E MEMORIA: $before MB antes y $after MB después de suspender"
Shot 3
TypeKeys '%f' 3
Shot 4
TypeKeys '{ESC}' 1

Start-Process $exe
Start-Sleep -Seconds 8
$copies = @(Get-Process LarpOptimized -ErrorAction SilentlyContinue).Count
if ($copies -eq 1) { Write-Host 'E2E OK: abrirlo otra vez no crea una segunda copia' }
else { $problems += "Hay $copies copias abiertas" }
Shot 5

$width = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Width
TypeKeys '^2' 2
CheckTitle 'Ctrl+2 va a la segunda pestaña' 'Wikipedia'
TypeKeys '^9' 2
foreach ($i in 1..12) { TypeKeys '^t' 2 }
$count = TabCount
Check 'hay 16 pestañas' ($count -eq 16) $count
Shot 6

# La X de la pestaña activa queda pegada a los botones; se pulsa dos veces en el mismo sitio.
# A la derecha de las pestañas van los botones +, buscar, memoria y los de la ventana (316 px).
Click ($width - 316)
Click ($width - 316)
$count = TabCount
Check 'la X cierra dos veces seguidas sin mover el ratón' ($count -eq 14) $count

# Muchas pestañas: deben verse todas (solo con el icono) y poder elegirse la primera.
foreach ($i in 1..38) { TypeKeys '^t' 1 }
Start-Sleep -Seconds 3
$count = TabCount
Check 'hay 52 pestañas' ($count -eq 52) $count
Shot 7
TypeKeys '^1' 1
TypeKeys '^9' 1
$app.Refresh()
# Con 52 pestañas en esta pantalla cada una mide unos 17 px: se pulsa la segunda, que es Wikipedia.
Click 24
CheckTitle 'con 52 pestañas se puede pulsar una del principio' 'Wikipedia'
Shot 25
TypeKeys '^9' 1
foreach ($i in 1..38) { TypeKeys '^w' 1 }
$count = TabCount
Check 'quedan 14 pestañas' ($count -eq 14) $count

Click ($width - 250)
Shot 8
[System.Windows.Forms.SendKeys]::SendWait('github')
Start-Sleep -Seconds 1
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
Start-Sleep -Seconds 2
CheckTitle 'el buscador de pestañas cambia a la elegida' 'GitHub'

Click 140 8 16
Shot 9
TypeKeys '{DOWN}{DOWN}{ENTER}' 4
$count = TabCount
Check 'cerrar las demás deja una pestaña' ($count -eq 1) $count
CheckTitle 'queda la pestaña elegida' 'GitHub'

# Favorito y sesión: se dejan dos páginas abiertas, se cierra y se vuelve a abrir.
TypeKeys '^d' 2
TypeKeys '^t' 3
TypeKeys 'es.wikipedia.org{ENTER}' 8

function CloseBrowser {
    $app.Refresh()
    $app.CloseMainWindow() | Out-Null
    if (!$app.WaitForExit(15000)) { $script:problems += 'No se cerró al pedirlo'; $app.Kill($true) }
}
CloseBrowser
Start-Sleep -Seconds 3

$app = Start-Process $exe -PassThru
Start-Sleep -Seconds 12
$app.Refresh()
[Win]::ShowWindow($app.MainWindowHandle, 3) | Out-Null
CheckTitle 'al abrir empieza en la página de inicio' 'Nueva pestaña'
TypeKeys '^+t' 8
$count = TabCount
Check 'la sesión vuelve sin cargar las pestañas que no se ven' ($count -eq 1) $count
CheckTitle 'vuelve a la pestaña que se estaba viendo' 'Wikipedia'
Shot 10
TypeKeys '^1' 8
CheckTitle 'la otra pestaña carga al abrirla' 'GitHub'
$count = TabCount
Check 'ahora hay dos pestañas cargadas' ($count -eq 2) $count
CloseBrowser

# Contraseñas: una página de inicio de sesión local, usada como lo haría una persona.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$server = Start-Process node -ArgumentList 'tests/login-server.mjs' -PassThru -WindowStyle Hidden
$login = 'http://127.0.0.1:8123/login'
$other = 'http://localhost:8123/login'
$secret = 'Clave-Segura-123'
$changed = 'Otra-Clave-456'
$vault = "$env:LOCALAPPDATA\LarpOptimized\claves.dat"

# Busca un control del navegador por su nombre, como lo haría un lector de pantalla.
function FindUI($name) {
    $automation = [System.Windows.Automation.AutomationElement]
    $mine = New-Object System.Windows.Automation.PropertyCondition($automation::ProcessIdProperty, $app.Id)
    $named = New-Object System.Windows.Automation.PropertyCondition($automation::NameProperty, $name)
    foreach ($window in $automation::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $mine)) {
        $element = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $named)
        if ($element -and !$element.Current.IsOffscreen) { return $element }
    }
}

function ClickUI($name) {
    $element = FindUI $name
    if (!$element) { Check "aparece '$name'" $false 'no está en pantalla'; return }
    ClickElement $element
}

function ClickElement($element) {
    $box = $element.Current.BoundingRectangle
    [Win]::SetCursorPos([int]($box.X + $box.Width / 2), [int]($box.Y + $box.Height / 2)) | Out-Null
    Start-Sleep -Milliseconds 300
    [Win]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero)
    [Win]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Seconds 2
}

function Go($url) { TypeKeys '^l' 1; TypeKeys "$url{ENTER}" 5 }
function Values { node tests/passwords.mjs valores }

function OpenBrowser {
    $script:app = Start-Process $exe -PassThru
    Start-Sleep -Seconds 12
    $script:app.Refresh()
    [Win]::ShowWindow($script:app.MainWindowHandle, 3) | Out-Null
}

OpenBrowser
Go $login
CheckTitle 'carga la página de acceso' 'Acceso de prueba'
node tests/passwords.mjs escribir ana $secret
Start-Sleep -Seconds 4
Check 'al iniciar sesión se ofrece guardar' ([bool](FindUI 'Guardar')) 'sin aviso'
Shot 11
ClickUI 'Guardar'
Check 'se crea el archivo de contraseñas' (Test-Path $vault) $vault
Check 'la contraseña no queda en texto claro' (!(Select-String -Path $vault -Pattern $secret -SimpleMatch -Quiet)) 'se lee en el archivo'

Go $login
$values = Values
Check 'la cuenta guardada se rellena sola' ($values -eq "ana|$secret") $values
node tests/passwords.mjs enviar
Start-Sleep -Seconds 4
Check 'no vuelve a preguntar por la misma contraseña' (!(FindUI 'Guardar') -and !(FindUI 'Actualizar')) 'aviso repetido'

Go $login
node tests/passwords.mjs escribir ana $changed
Start-Sleep -Seconds 4
ClickUI 'Actualizar'
CloseBrowser
OpenBrowser
Go $login
$values = Values
Check 'al cerrar y abrir se rellena la contraseña actualizada' ($values -eq "ana|$changed") $values

# Cambio de clave en una página sin campo de usuario: debe actualizar la cuenta, no crear otra.
$final = 'Clave-Final-789'
Go 'http://127.0.0.1:8123/cambiar'
node tests/passwords.mjs cambiar $changed $final
Start-Sleep -Seconds 4
Check 'al cambiar la clave se ofrece actualizar' ([bool](FindUI 'Actualizar')) 'sin aviso de actualizar'
ClickUI 'Actualizar'
Go $login
$values = Values
Check 'la cuenta queda con la clave nueva' ($values -eq "ana|$final") $values
$changed = $final

Go $other
$values = Values
Check 'no se rellena en otro sitio' ($values -eq '|') $values
node tests/passwords.mjs escribir luis 'Clave-de-luis'
Start-Sleep -Seconds 4
ClickUI 'Nunca en este sitio'
Go $other
node tests/passwords.mjs escribir luis 'Clave-de-luis'
Start-Sleep -Seconds 4
Check 'después de "Nunca" no pregunta' (!(FindUI 'Guardar')) 'aviso'

Go $login
ClickUI 'Contraseñas de este sitio'
Shot 12
ClickUI 'Administrar contraseñas…'
Shot 13
ClickUI 'Copiar contraseña'
$copied = Get-Clipboard
Check 'copiar contraseña llega al portapapeles' ($copied -eq $changed) $copied
ClickUI 'Mostrar'
Shot 14
ClickUI 'Eliminar'
[System.Windows.Forms.SendKeys]::SendWait('{LEFT}{ENTER}')
Start-Sleep -Seconds 2
[System.Windows.Forms.SendKeys]::SendWait('{ESC}')
Start-Sleep -Seconds 2
Go $login
$values = Values
Check 'al eliminarla deja de rellenarse' ($values -eq '|') $values
CloseBrowser

# Navegador predeterminado: se comprueba el registro y se abre con la misma orden que usaría Windows.
$link = 'http://127.0.0.1:8123/dentro'
$capabilities = (Get-ItemProperty 'HKCU:\Software\RegisteredApplications').LarpOptimized
Check 'Windows lo ve como navegador' ($capabilities -and (Test-Path "HKCU:\$capabilities\URLAssociations")) $capabilities
$command = (Get-ItemProperty 'HKCU:\Software\Classes\LarpOptimizedHTML\shell\open\command').'(default)'
Check 'la orden para abrir enlaces apunta al programa' ($command -eq "`"$exe`" `"%1`"") $command

$script:app = Start-Process $exe -ArgumentList "`"$link`"" -PassThru
Start-Sleep -Seconds 12
$app.Refresh()
[Win]::ShowWindow($app.MainWindowHandle, 3) | Out-Null
CheckTitle 'con el navegador cerrado, el enlace se abre al arrancar' 'Dentro'
$count = TabCount
Check 'sin una pestaña vacía de más' ($count -eq 1) $count

$file = Join-Path $env:TEMP 'pagina de prueba.html'
Set-Content $file '<!doctype html><meta charset="utf-8"><title>Archivo local</title>'
Start-Process $exe -ArgumentList "`"$file`""
Start-Sleep -Seconds 6
CheckTitle 'un archivo HTML llega a la copia abierta' 'Archivo local'
Start-Process $exe -ArgumentList "`"$login`""
Start-Sleep -Seconds 6
CheckTitle 'un enlace web llega a la copia abierta' 'Acceso de prueba'
$count = TabCount
$copies = @(Get-Process LarpOptimized -ErrorAction SilentlyContinue).Count
Check 'cada enlace en su pestaña y una sola copia' ($count -eq 3 -and $copies -eq 1) "$count pestañas, $copies copias"

Start-Process $exe -ArgumentList '"javascript:alert(1)"'
Start-Sleep -Seconds 6
CheckTitle 'un argumento que no es una página se ignora' 'Nueva pestaña'

# Sugerencias de la barra: salen del historial y los favoritos.
TypeKeys '^l' 1
TypeKeys 'git' 3
Shot 16
TypeKeys '{DOWN}{ENTER}' 8
CheckTitle 'con las flechas y Enter se abre la sugerencia' 'GitHub'
TypeKeys '^l' 1
TypeKeys 'wiki' 3
# Clic en la primera fila de la lista, justo debajo de la barra.
[Win]::SetCursorPos(400, 97) | Out-Null
Start-Sleep -Milliseconds 500
[Win]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero)
[Win]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
Start-Sleep -Seconds 8
CheckTitle 'al hacer clic en una sugerencia se abre' 'Wikipedia'

TypeKeys '%f' 2
ClickUI 'Acerca de LarpOptimized'
Shot 18
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
Start-Sleep -Seconds 1

# El menú abre la configuración de Windows; la captura muestra a qué página llega.
TypeKeys '%f' 2
ClickUI 'Ajustes'
Check 'con mucha RAM el modo ahorro no se activa solo' ([bool](FindUI 'Modo ahorro (suspender tras 1 minuto)')) 'texto del menú'
ClickUI 'Usar como navegador predeterminado…'
Start-Sleep -Seconds 8
Shot 15
Get-Process SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force
CloseBrowser

# Un equipo de 4 GB se simula con un parámetro de prueba.
$script:app = Start-Process $exe -ArgumentList '--ram-mb=4096' -PassThru
Start-Sleep -Seconds 12
$app.Refresh()
[Win]::ShowWindow($app.MainWindowHandle, 3) | Out-Null
TypeKeys '%f' 2
ClickUI 'Ajustes'
Check 'con 4 GB el modo ahorro se activa solo' ([bool](FindUI 'Modo ahorro (automático: poca RAM)')) 'texto del menú'
Shot 17
[System.Windows.Forms.SendKeys]::SendWait('{ESC}{ESC}')
Start-Sleep -Seconds 2
CloseBrowser
Stop-Process -Id $server.Id

# Página de inicio: logos de los sitios, reloj, clima y fondos.
function Inicio { node tests/home.mjs estado | ConvertFrom-Json }
function Keys($text, $wait) { [System.Windows.Forms.SendKeys]::SendWait($text); Start-Sleep -Seconds $wait }
# Clic de verdad en el botón "Personalizar", abajo a la derecha de la página.
function Customize {
    $area = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    [Win]::SetCursorPos($area.Right - 70, $area.Bottom - 30) | Out-Null
    Start-Sleep -Milliseconds 300
    [Win]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero)
    [Win]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Seconds 2
}
$data = "$env:LOCALAPPDATA\LarpOptimized"

OpenBrowser
Go 'https://es.wikipedia.org'
Start-Sleep -Seconds 4
Go 'https://example.com'
Go 'https://github.com'
Start-Sleep -Seconds 4
TypeKeys '%{HOME}' 6
$state = Inicio
Check 'los sitios visitados muestran su logo' ($state.logos -ge 2) "$($state.logos) logos"
Check 'el reloj marca la hora y la fecha' ($state.hora -match '\d{1,2}:\d{2}' -and $state.fecha) "$($state.hora) / $($state.fecha)"
Shot 19
Start-Sleep -Seconds 10
$plain = Memory

Customize
Check 'el botón Personalizar abre las opciones' ([bool](FindUI 'Organizar los bloques')) 'sin menú'
Shot 20
ClickUI 'Mostrar en la página'
ClickUI 'Clima'
Keys 'Bogota{ENTER}' 7
Shot 21
Keys '{ENTER}' 10
$state = Inicio
Check 'la tarjeta del clima muestra la temperatura' ($state.clima -match '°' -and $state.detalle -like '*Bogot*') "$($state.clima) / $($state.detalle)"

# El equipo de pruebas usa la región de EE. UU. (°F): se cambia a la otra unidad.
$unit = $state.clima.Substring($state.clima.Length - 1)
Customize
ClickUI 'Temperatura en °F'
Start-Sleep -Seconds 8
$state = Inicio
Check 'la unidad de temperatura se puede cambiar' ($state.clima -match '°[CF]$' -and !$state.clima.EndsWith($unit)) "$unit -> $($state.clima)"

Customize
ClickUI 'Fondo'
ClickUI 'Amanecer'
$state = Inicio
Check 'el fondo de color se aplica' ($state.fondo -eq 'fondo' -and $state.estilo -like '*#ff9a76*') $state.estilo
Shot 22

$picture = New-Object System.Drawing.Bitmap 3000, 2000
$graphics = [System.Drawing.Graphics]::FromImage($picture)
$area = New-Object System.Drawing.Rectangle 0, 0, 3000, 2000
$brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush $area, ([System.Drawing.Color]::SeaGreen), ([System.Drawing.Color]::MidnightBlue), 45
$graphics.FillRectangle($brush, $area)
$graphics.FillEllipse([System.Drawing.Brushes]::Gold, 2200, 250, 450, 450)
$picture.Save('C:\larp-fondo.png', [System.Drawing.Imaging.ImageFormat]::Png)
$graphics.Dispose(); $picture.Dispose()

Customize
ClickUI 'Fondo'
ClickUI 'Elegir imagen…'
Start-Sleep -Seconds 3
Keys 'C:\larp-fondo.png{ENTER}' 7
$size = (Get-Item "$data\fondo.jpg" -ErrorAction SilentlyContinue).Length
Check 'la imagen propia se guarda reducida' ($size -gt 0 -and $size -le 500000) "$size bytes"
$state = Inicio
Check 'la imagen propia se ve de fondo' ($state.estilo -like '*data:image/jpeg*') $state.estilo
Shot 23
Start-Sleep -Seconds 10
$heavy = Memory
Write-Host "E2E MEMORIA inicio: $plain MB sin fondo ni clima, $heavy MB con imagen propia y clima"

Customize
ClickUI 'Mostrar en la página'
ClickUI 'Reloj y fecha'
$state = Inicio
Check 'el reloj se puede quitar' (!$state.hora) $state.hora
Customize
ClickUI 'Mostrar en la página'
ClickUI 'Reloj y fecha'

CloseBrowser
OpenBrowser
Start-Sleep -Seconds 6
$state = Inicio
Check 'la personalización se conserva al reabrir' ($state.hora -and $state.clima -match '°' -and $state.estilo -like '*data:image/jpeg*') "$($state.hora) / $($state.clima)"

# Cambio hecho mientras se está en una web: al volver con Atrás, el inicio ya está al día.
Go 'https://example.com'
TypeKeys '%f' 2
ClickUI 'Ajustes'
ClickUI 'Página de inicio'
ClickUI 'Fondo'
ClickUI 'Mar'
TypeKeys '%{LEFT}' 6
$state = Inicio
Check 'al volver atrás el inicio está al día' ($state.estilo -like '*#0f2027*') $state.estilo
Shot 24

Go 'https://example.com'
node tests/home.mjs atacar
Start-Sleep -Seconds 3
Check 'una web no puede abrir el menú de personalizar' (!(FindUI 'Organizar los bloques')) 'se abrió'

# Al borrar los datos solo quedan los logos de los favoritos.
$before = @(Get-ChildItem "$data\iconos" -ErrorAction SilentlyContinue).Count
TypeKeys '^+{DEL}' 3
Keys '{LEFT}{ENTER}' 3
Keys '{ENTER}' 6
$after = @(Get-ChildItem "$data\iconos" -ErrorAction SilentlyContinue).Count
Check 'al borrar datos se borran los logos del historial' ($before -ge 2 -and $after -eq 1) "$before antes, $after después"
CloseBrowser

# Bloques de la página de inicio y temas.
function Home($expression) { (node tests/home.mjs ejecutar $expression) -join ' ' }
function Blocks { Home 'Array.from(document.querySelectorAll(`.bloque`), b => b.dataset.id + b.classList[1]).join()' }
function Press($selector) { Home "document.querySelector(``$selector``).click()" | Out-Null; Start-Sleep -Seconds 3 }
function Colour($name) { Home "getComputedStyle(document.documentElement).getPropertyValue(``--$name``)" }

OpenBrowser
Start-Sleep -Seconds 6
Write-Host "E2E AVISO: bloques al empezar: $(Blocks)"
Press '[data-op=organizar]'
$controls = [int](Home 'document.querySelectorAll(`.barra`).length')
Check 'Organizar muestra los controles de cada bloque' ($controls -ge 4) "$controls"
Press '[data-op=poner][data-id=calendario]'
Press '[data-op=poner][data-id=nota]'
$now = Blocks
Check 'se pueden añadir calendario y nota' ($now -match 'calendariot2' -and $now -match 'notat2') $now
Shot 29
Press '[data-id=calendario] [data-op=tamano]'
$now = Blocks
Check 'un bloque cambia de ancho' ($now -match 'calendariot4') $now
Press '[data-id=calendario] [data-op=tamano]'
Press '[data-id=calendario] [data-op=tamano]'
$first = (Blocks).Split(',')[0]
Press '[data-id=reloj] [data-paso=''1'']'
$now = Blocks
Check 'las flechas mueven un bloque' ($now.Split(',')[0] -ne $first) "$first -> $now"
node tests/home.mjs arrastrar nota reloj | Out-Null
Start-Sleep -Seconds 3
$now = Blocks
Check 'un bloque se mueve arrastrándolo' ($now.IndexOf('nota') -ge 0 -and $now.IndexOf('nota') -lt $now.IndexOf('reloj')) $now
Press '[data-id=favoritos] [data-op=quitar]'
Check 'un bloque se puede quitar' ((Blocks) -notmatch 'favoritos') (Blocks)
Press '[data-op=poner][data-id=favoritos]'
Check 'y volver a poner' ((Blocks) -match 'favoritos') (Blocks)
Shot 30
Press 'button.listo'
$controls = [int](Home 'document.querySelectorAll(`.barra`).length')
Check 'Listo termina de organizar' ($controls -eq 0) "$controls"
node tests/home.mjs escribir 'Comprar pan y leche' | Out-Null
Start-Sleep -Seconds 3
$layout = Blocks
Shot 31
CloseBrowser
OpenBrowser
Start-Sleep -Seconds 6
$note = Home 'document.getElementById(`nota`)?.value'
Check 'la nota se conserva al reabrir' ($note -eq 'Comprar pan y leche') $note
Check 'la colocación se conserva al reabrir' ((Blocks) -eq $layout) "$layout / $(Blocks)"

TypeKeys '%f' 2
ClickUI 'Ajustes'
ClickUI 'Tema'
Shot 32
ClickUI 'Rosa'
Start-Sleep -Seconds 3
Check 'un tema nuevo se aplica' ((Colour 'bottom') -eq '#f8cfe0') (Colour 'bottom')
Shot 33
TypeKeys '%f' 2
ClickUI 'Ajustes'
ClickUI 'Tema'
ClickUI 'Mi color, oscuro…'
Start-Sleep -Seconds 2
Shot 34
Keys '{ENTER}' 4
$colour = Colour 'logo'
Check 'se puede elegir un color propio' ((Get-Content "$data\ajustes.json" -Raw) -match '"Theme":"Mi color, oscuro"' -and (Colour 'bottom') -ne '#f8cfe0') $colour
Shot 35
Customize
ClickUI 'Fondo'
ClickUI 'Mar'
Customize
ClickUI 'Tema'
ClickUI 'Según mi fondo'
Start-Sleep -Seconds 3
$colour = Colour 'logo'
# El fondo «Mar» es verde azulado: más verde que rojo (el color propio anterior era morado, al revés).
$red = [Convert]::ToInt32($colour.Substring(1, 2), 16)
$green = [Convert]::ToInt32($colour.Substring(3, 2), 16)
Check 'el navegador toma el color del fondo' ($green -gt $red) $colour
Shot 36
TypeKeys '%f' 2
ClickUI 'Ajustes'
ClickUI 'Tema'
ClickUI 'Claro'
CloseBrowser

# Menús, traductor y YouTube.
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
# Un certificado que nadie avala, para comprobar el aviso.
$openssl = "$env:ProgramFiles\Git\usr\bin\openssl.exe"
& $openssl req -x509 -newkey rsa:2048 -nodes -days 2 -subj '/CN=127.0.0.1' -keyout "$env:TEMP\larp-key.pem" -out "$env:TEMP\larp-cert.pem" 2>$null
$env:LARP_CERT = "$env:TEMP\larp-cert.pem"
$env:LARP_KEY = "$env:TEMP\larp-key.pem"
$server = Start-Process node -ArgumentList 'tests/login-server.mjs' -PassThru -WindowStyle Hidden
function Page($part, $expression) { (node tests/pagina.mjs $part $expression) -join ' ' }
# Clic de verdad en una zona vacía de la página, a la izquierda.
function ClickPage {
    [Win]::SetCursorPos(150, [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea.Bottom - 120) | Out-Null
    Start-Sleep -Milliseconds 300
    [Win]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 120
    [Win]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Seconds 2
}
function MenuOpen { [bool](FindUI 'Acerca de LarpOptimized') }

OpenBrowser
Go 'http://127.0.0.1:8123/ingles'
$dots = 'Menú (Alt+F)'
ClickUI $dots
Check 'los tres puntos abren el menú' (MenuOpen) 'cerrado'
ClickUI $dots
Check 'pulsarlos otra vez lo cierra' (!(MenuOpen)) 'sigue abierto'
ClickUI $dots
Check 'la siguiente pulsación vuelve a abrirlo' (MenuOpen) 'no abre'
ClickPage
Check 'un clic en la página cierra el menú' (!(MenuOpen)) 'sigue abierto'
ClickUI $dots
ClickUI 'Ajustes'
ClickPage
Check 'también con un submenú abierto' (!(MenuOpen)) 'sigue abierto'
ClickUI 'Bloqueador de anuncios'
ClickUI 'Bloqueador de anuncios'
Check 'el escudo se cierra al pulsarlo otra vez' (!(FindUI 'Bloquear anuncios y rastreadores')) 'sigue abierto'

ClickUI 'Traducir página'
Shot 28
ClickUI 'Traducir al español'
Start-Sleep -Seconds 10
$all = Page '8123/ingles' 'document.body.innerText'
Write-Host "E2E AVISO: traducido: $all"
Write-Host "E2E AVISO: estructura: $(Page '8123/ingles' 'document.getElementById(`gato`).innerHTML')"
Check 'la página se traduce sin salir de su dirección' ($all -match 'gato' -and $all -match 'amigos') $all
$signs = Page '8123/ingles' 'document.getElementById(`simbolos`).textContent'
# El "&" se puede traducir como "y": lo que no debe salir son códigos como &amp;.
Check 'los signos y comillas salen bien' ($signs -match '1 < 2' -and $signs -notmatch '&(lt|gt|amp|quot|#\d+);') $signs
Check 'no se repiten los signos de puntuación' ($all -notmatch '\.\s*\.|,\s*,') $all
$note = Page '8123/ingles' 'document.getElementById(`nota`).value'
Check 'lo escrito en los campos no se toca' ($note -eq 'Do not translate this') $note
Page '8123/ingles' 'document.body.insertAdjacentHTML(`beforeend`, `<p id=nuevo>The house is very big.</p>`)' | Out-Null
Start-Sleep -Seconds 6
$new = Page '8123/ingles' 'document.getElementById(`nuevo`).textContent'
Check 'lo que aparece después también se traduce' ($new -match 'casa') $new
ClickUI 'Traducir página'
ClickUI 'Ver original'
Start-Sleep -Seconds 3
$old = Page '8123/ingles' 'document.getElementById(`gato`).textContent'
Check 'Ver original lo deja como estaba' ($old -eq 'The black cat is sleeping on the old wooden chair.') $old
ClickUI 'Traducir página'
ClickUI 'Traducir al español'
Start-Sleep -Seconds 8
Page '8123/ingles' 'document.querySelector(`a`).click()' | Out-Null
Start-Sleep -Seconds 8
$next = Page '8123/ingles2' 'document.getElementById(`perro`).textContent'
Check 'al seguir un enlace del sitio sigue traducido' ($next -match 'perro') $next

Go 'https://en.wikipedia.org/wiki/Web_browser'
ClickUI 'Traducir página'
ClickUI 'Traducir al español'
Start-Sleep -Seconds 12
$article = Page 'en.wikipedia.org' 'document.getElementById(`mw-content-text`).innerText.slice(0, 1500)'
Write-Host "E2E AVISO: artículo: $article"
$repeated = [regex]::Matches($article, ',\s*,|(?<!\.)\.\s?\.(?!\.)|,\)').Count
Write-Host "E2E AVISO: signos repetidos en el artículo: $repeated"
Check 'un artículo real se traduce' ($article -match 'navegador') 'sin texto en español'
Shot 26

# YouTube: se comprueba que el código se aplica y se quita; que no salgan anuncios no se puede asegurar aquí.
Go 'https://www.youtube.com/watch?v=jNQXAC9IVRw'
Start-Sleep -Seconds 10
$state = Page 'youtube.com' 'String(window.__larpYouTube)'
Check 'en YouTube se aplica el bloqueo de anuncios de vídeo' ($state -eq 'true') $state
Write-Host "E2E AVISO: youtube $(Page 'youtube.com' 'JSON.stringify([window.ytInitialPlayerResponse?.playabilityStatus?.status, !!window.ytInitialPlayerResponse?.adPlacements, document.querySelector(`video`)?.currentTime, !!document.querySelector(`.ad-showing`)])')"
Shot 27
ClickUI 'Bloqueador de anuncios'
ClickUI 'Bloquear en este sitio (youtube.com)'
Start-Sleep -Seconds 10
$state = Page 'youtube.com' 'String(window.__larpYouTube)'
Check 'al desmarcar el sitio deja de aplicarse' ($state -eq 'undefined') $state
ClickUI 'Bloqueador de anuncios'
ClickUI 'Bloquear en este sitio (youtube.com)'
Start-Sleep -Seconds 10
$state = Page 'youtube.com' 'String(window.__larpYouTube)'
Check 'al marcarlo vuelve a aplicarse' ($state -eq 'true') $state

# Certificado no válido: aunque se decida continuar, no debe aparecer el candado.
$bad = 'El certificado de este sitio no es válido: no escribas datos'
Go 'https://127.0.0.1:8443/dentro'
Shot 37
Page '8443' 'document.getElementById(`details-button`)?.click(); document.getElementById(`proceed-link`)?.click()' | Out-Null
Start-Sleep -Seconds 6
$app.Refresh()
Write-Host "E2E AVISO: tras continuar, el título es $($app.MainWindowTitle)"
Check 'un certificado no válido se avisa junto a la dirección' ([bool](FindUI $bad)) 'sin aviso'
Shot 38
Go 'https://example.com'
Check 'el aviso desaparece en un sitio correcto' (!(FindUI $bad) -and (FindUI 'Conexión cifrada')) 'sigue el aviso'
Go 'https://127.0.0.1:8443/dentro'
Check 'al volver al sitio el aviso sigue' ([bool](FindUI $bad)) 'sin aviso'
CloseBrowser

# Como tras una actualización: las pestañas vuelven solas una vez.
$settings = Get-Content "$data\ajustes.json" -Raw | ConvertFrom-Json
$settings.RestoreOnce = $true
$settings | ConvertTo-Json -Depth 5 -Compress | Set-Content "$data\ajustes.json"
OpenBrowser
$count = TabCount
$again = (Get-Content "$data\ajustes.json" -Raw | ConvertFrom-Json).RestoreOnce
$app.Refresh()
Check 'tras actualizar se recuperan las pestañas, solo una vez' ($app.MainWindowTitle -notlike 'Nueva pestaña*' -and !$again) "$($app.MainWindowTitle), $again"
Write-Host "E2E AVISO: al reabrir, aviso de certificado: $([bool](FindUI $bad))"

# La memoria junto a los botones de la ventana.
function FindLike($pattern) {
    $automation = [System.Windows.Automation.AutomationElement]
    $mine = New-Object System.Windows.Automation.PropertyCondition($automation::ProcessIdProperty, $app.Id)
    $button = New-Object System.Windows.Automation.PropertyCondition($automation::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)
    foreach ($window in $automation::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $mine)) {
        foreach ($element in $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, $button)) {
            if ($element.Current.Name -like $pattern) { return $element }
        }
    }
}
Go 'https://es.wikipedia.org'
TypeKeys '^t' 3
Go 'https://github.com'
Start-Sleep -Seconds 8
$indicator = (FindLike 'Memoria en uso*').Current.Name
$shown = [int]($indicator -replace '\D')
$real = Memory
Write-Host "E2E MEMORIA: el indicador dice $shown MB y Windows suma $real MB"
Check 'la memoria mostrada es la del navegador entero' ([Math]::Abs($shown - $real) -le [Math]::Max(40, $real * 0.2)) "$shown frente a $real"
Shot 39
# El texto cambia cada pocos segundos: se pulsa el control encontrado, sin volver a buscarlo por nombre.
ClickElement (FindLike 'Memoria en uso*')
Check 'al pulsarla se ve el reparto' ([bool](FindUI 'Liberar memoria ahora')) 'sin menú'
Shot 40
ClickUI 'Liberar memoria ahora'
Start-Sleep -Seconds 6
Write-Host "E2E MEMORIA: $((FindLike 'Memoria en uso*').Current.Name) después de liberar ($(Memory) MB según Windows)"

# Los botones de la ventana, que ahora dibuja el navegador.
$handle = $app.MainWindowHandle
function Bounds { $r = New-Object int[] 4; [Win]::GetWindowRect($handle, $r) | Out-Null; $r }
function Drag($x, $y, $toX, $toY) {
    [Win]::SetCursorPos($x, $y) | Out-Null
    Start-Sleep -Milliseconds 300
    [Win]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero)
    foreach ($step in 1..10) {
        Start-Sleep -Milliseconds 60
        [Win]::SetCursorPos($x + ($toX - $x) * $step / 10, $y + ($toY - $y) * $step / 10) | Out-Null
        [Win]::mouse_event(1, 0, 0, 0, [IntPtr]::Zero)
    }
    Start-Sleep -Milliseconds 200
    [Win]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Seconds 2
}
# Un punto libre de la barra de pestañas, justo antes de la memoria.
function Free { $box = (FindLike 'Memoria en uso*').Current.BoundingRectangle; [int]($box.X - 8); [int]($box.Y + 8) }

Check 'empieza maximizada' ([Win]::IsZoomed($handle)) (Bounds)
ClickUI 'Restaurar'
Check 'el botón Restaurar reduce la ventana' (![Win]::IsZoomed($handle)) (Bounds)
$from = Bounds
$x, $y = Free
Drag $x $y ($x - 12) ($y + 30)
$to = Bounds
Check 'la ventana se arrastra desde la barra de pestañas' ($to[0] -ne $from[0] -and $to[1] -ne $from[1] -and ($to[2] - $to[0]) -eq ($from[2] - $from[0])) "$from -> $to"
Shot 41
$x, $y = Free
[Win]::SetCursorPos($x, $y) | Out-Null
foreach ($i in 1..2) { [Win]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [Win]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 80 }
Start-Sleep -Seconds 3
Check 'doble clic en la barra maximiza' ([Win]::IsZoomed($handle)) (Bounds)
ClickUI 'Minimizar'
Check 'el botón Minimizar funciona' ([Win]::IsIconic($handle)) (Bounds)
[Win]::ShowWindow($handle, 9) | Out-Null
Start-Sleep -Seconds 2
Check 'al volver sigue maximizada' ([Win]::IsZoomed($handle)) (Bounds)
$maximized = Bounds
TypeKeys '{F11}' 3
$full = Bounds
$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
Check 'F11 ocupa toda la pantalla' ($full[0] -eq 0 -and $full[1] -eq 0 -and $full[2] -eq $screen.Width -and $full[3] -eq $screen.Height) "$full"
Shot 42
TypeKeys '{F11}' 3
Check 'al salir de pantalla completa vuelve como estaba' ([Win]::IsZoomed($handle) -and "$(Bounds)" -eq "$maximized" -and [bool](FindUI 'Minimizar')) "$maximized -> $(Bounds)"
Shot 43
ClickUI 'Cerrar'
Check 'el botón Cerrar cierra el navegador' ($app.WaitForExit(15000)) 'sigue abierto'
Stop-Process -Id $server.Id

$data = "$env:LOCALAPPDATA\LarpOptimized"
if (Test-Path "$data\errores.log") { Write-Host 'E2E AVISO: hay errores registrados'; Get-Content "$data\errores.log" -TotalCount 30 }
if (Test-Path "$data\ajustes.json") { Write-Host "E2E ajustes: $(Get-Content "$data\ajustes.json" -Raw)" }
else { Write-Host 'E2E AVISO: no se guardaron ajustes (el bloqueador no contó nada)' }
if (!(Test-Path "$data\historial.json")) { $problems += 'No se guardó el historial' }
Check 'el favorito quedó guardado' ([bool](Select-String -Path "$data\favoritos.json" -Pattern 'github.com' -Quiet -ErrorAction SilentlyContinue)) 'favoritos.json'
Check 'la descarga llegó a la carpeta Descargas' (Test-Path "$env:USERPROFILE\Downloads\larp-prueba.txt") 'larp-prueba.txt'

if ($problems) { throw ($problems -join '; ') }
Write-Host 'E2E TODO CORRECTO'
