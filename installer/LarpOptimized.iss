; Instalador por usuario (no pide permisos de administrador).
[Setup]
AppId={{B7E4C2A1-5D3F-4E8B-9C61-2A7F0D9E4B35}
AppName=LarpOptimized
AppVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\LarpOptimized
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\publish
OutputBaseFilename=LarpOptimized-Setup
SetupIconFile=..\src\LarpOptimized\logo.ico
UninstallDisplayIcon={app}\LarpOptimized.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ChangesAssociations=yes

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
Source: "..\publish\LarpOptimized.exe"; DestDir: "{app}"; Flags: ignoreversion
; Instalador oficial de Microsoft para el motor web; solo se usa si el equipo no lo tiene.
Source: "..\publish\MicrosoftEdgeWebview2Setup.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall; Check: NeedsWebView2

[Icons]
Name: "{autoprograms}\LarpOptimized"; Filename: "{app}\LarpOptimized.exe"
Name: "{autodesktop}\LarpOptimized"; Filename: "{app}\LarpOptimized.exe"

[Registry]
; Para que Windows lo ofrezca como navegador. Solo afecta al usuario que instala y se borra al desinstalar.
#define Client "Software\Clients\StartMenuInternet\LarpOptimized"
#define Page "Software\Classes\LarpOptimizedHTML"
Root: HKCU; Subkey: "{#Page}"; ValueType: string; ValueData: "Documento HTML"; Flags: uninsdeletekey
Root: HKCU; Subkey: "{#Page}\Application"; ValueType: string; ValueName: "ApplicationName"; ValueData: "LarpOptimized"
Root: HKCU; Subkey: "{#Page}\Application"; ValueType: string; ValueName: "ApplicationIcon"; ValueData: "{app}\LarpOptimized.exe,0"
Root: HKCU; Subkey: "{#Page}\DefaultIcon"; ValueType: string; ValueData: "{app}\LarpOptimized.exe,0"
Root: HKCU; Subkey: "{#Page}\shell\open\command"; ValueType: string; ValueData: """{app}\LarpOptimized.exe"" ""%1"""
Root: HKCU; Subkey: "{#Client}"; ValueType: string; ValueData: "LarpOptimized"; Flags: uninsdeletekey
Root: HKCU; Subkey: "{#Client}\DefaultIcon"; ValueType: string; ValueData: "{app}\LarpOptimized.exe,0"
Root: HKCU; Subkey: "{#Client}\shell\open\command"; ValueType: string; ValueData: """{app}\LarpOptimized.exe"""
Root: HKCU; Subkey: "{#Client}\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "LarpOptimized"
Root: HKCU; Subkey: "{#Client}\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "Navegador ligero para Windows 10 y 11"
Root: HKCU; Subkey: "{#Client}\Capabilities"; ValueType: string; ValueName: "ApplicationIcon"; ValueData: "{app}\LarpOptimized.exe,0"
Root: HKCU; Subkey: "{#Client}\Capabilities\StartMenu"; ValueType: string; ValueName: "StartMenuInternet"; ValueData: "LarpOptimized"
Root: HKCU; Subkey: "{#Client}\Capabilities\URLAssociations"; ValueType: string; ValueName: "http"; ValueData: "LarpOptimizedHTML"
Root: HKCU; Subkey: "{#Client}\Capabilities\URLAssociations"; ValueType: string; ValueName: "https"; ValueData: "LarpOptimizedHTML"
Root: HKCU; Subkey: "{#Client}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".htm"; ValueData: "LarpOptimizedHTML"
Root: HKCU; Subkey: "{#Client}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".html"; ValueData: "LarpOptimizedHTML"
Root: HKCU; Subkey: "Software\Classes\.htm\OpenWithProgids"; ValueType: string; ValueName: "LarpOptimizedHTML"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.html\OpenWithProgids"; ValueType: string; ValueName: "LarpOptimizedHTML"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "LarpOptimized"; ValueData: "{#Client}\Capabilities"; Flags: uninsdeletevalue

[Run]
Filename: "{tmp}\MicrosoftEdgeWebview2Setup.exe"; Parameters: "/silent /install"; StatusMsg: "Instalando Microsoft Edge WebView2 (necesita internet)..."; Check: NeedsWebView2
Filename: "{app}\LarpOptimized.exe"; Description: "Abrir LarpOptimized"; Flags: nowait postinstall skipifsilent
; Tras actualizar desde el navegador (/relaunch=1) se vuelve a abrir.
Filename: "{app}\LarpOptimized.exe"; Flags: nowait; Check: ShouldRelaunch

[Code]
function HasWebView2(Root: Integer; Base: String): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(Root, Base + '\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', Version)
    and (Version <> '') and (Version <> '0.0.0.0');
end;

function NeedsWebView2: Boolean;
begin
  Result := not (HasWebView2(HKLM32, 'SOFTWARE') or HasWebView2(HKCU, 'Software'));
end;

function ShouldRelaunch: Boolean;
begin
  Result := ExpandConstant('{param:relaunch|0}') = '1';
end;
