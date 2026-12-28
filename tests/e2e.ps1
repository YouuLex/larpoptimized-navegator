# Instala el navegador, lo usa como una persona y guarda capturas en el registro.
$ErrorActionPreference = 'Stop'
$problems = @()

$setup = Start-Process publish\LarpOptimized-Setup.exe -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
if ($setup.ExitCode) { throw "El instalador devolvió $($setup.ExitCode)" }
$exe = "$env:LOCALAPPDATA\Programs\LarpOptimized\LarpOptimized.exe"
if (!(Test-Path $exe)) { throw 'No se instaló el programa' }
if (!(Test-Path (Join-Path ([Environment]::GetFolderPath('Desktop')) 'LarpOptimized.lnk'))) { throw 'Falta el acceso directo del escritorio' }

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type 'using System; using System.Runtime.InteropServices; public static class Win { [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr w, int c); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w); }'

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

$app.Refresh()
$app.CloseMainWindow() | Out-Null
if (!$app.WaitForExit(15000)) { $problems += 'No se cerró al pedirlo'; $app.Kill($true) }

$data = "$env:LOCALAPPDATA\LarpOptimized"
if (Test-Path "$data\errores.log") { Write-Host 'E2E AVISO: hay errores registrados'; Get-Content "$data\errores.log" -TotalCount 30 }
if (Test-Path "$data\ajustes.json") { Write-Host "E2E ajustes: $(Get-Content "$data\ajustes.json" -Raw)" }
else { Write-Host 'E2E AVISO: no se guardaron ajustes (el bloqueador no contó nada)' }
if (!(Test-Path "$data\historial.json")) { $problems += 'No se guardó el historial' }

if ($problems) { throw ($problems -join '; ') }
Write-Host 'E2E TODO CORRECTO'
