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
Add-Type 'using System; using System.Runtime.InteropServices; public static class Win { [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr w, int c); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w); [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y); [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int x, int y, int data, IntPtr extra); }'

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
    [Win]::SetCursorPos($x, 46) | Out-Null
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
Click ($width - 88)
Click ($width - 88)
$count = TabCount
Check 'la X cierra dos veces seguidas sin mover el ratón' ($count -eq 14) $count

[Win]::SetCursorPos(300, 46) | Out-Null
foreach ($i in 1..16) { [Win]::mouse_event(0x800, 0, 0, 120, [IntPtr]::Zero); Start-Sleep -Milliseconds 150 }
Start-Sleep -Seconds 1
Shot 7
Click 200
CheckTitle 'la rueda lleva al principio y se puede elegir una pestaña' 'Wikipedia'

Click ($width - 22)
Shot 8
[System.Windows.Forms.SendKeys]::SendWait('github')
Start-Sleep -Seconds 1
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
Start-Sleep -Seconds 2
CheckTitle 'el buscador de pestañas cambia a la elegida' 'GitHub'

Click 300 8 16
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

$data = "$env:LOCALAPPDATA\LarpOptimized"
if (Test-Path "$data\errores.log") { Write-Host 'E2E AVISO: hay errores registrados'; Get-Content "$data\errores.log" -TotalCount 30 }
if (Test-Path "$data\ajustes.json") { Write-Host "E2E ajustes: $(Get-Content "$data\ajustes.json" -Raw)" }
else { Write-Host 'E2E AVISO: no se guardaron ajustes (el bloqueador no contó nada)' }
if (!(Test-Path "$data\historial.json")) { $problems += 'No se guardó el historial' }
Check 'el favorito quedó guardado' ([bool](Select-String -Path "$data\favoritos.json" -Pattern 'github.com' -Quiet -ErrorAction SilentlyContinue)) 'favoritos.json'
Check 'la descarga llegó a la carpeta Descargas' (Test-Path "$env:USERPROFILE\Downloads\larp-prueba.txt") 'larp-prueba.txt'

if ($problems) { throw ($problems -join '; ') }
Write-Host 'E2E TODO CORRECTO'
