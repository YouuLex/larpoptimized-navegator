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

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
Source: "..\publish\LarpOptimized.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\LarpOptimized"; Filename: "{app}\LarpOptimized.exe"
Name: "{autodesktop}\LarpOptimized"; Filename: "{app}\LarpOptimized.exe"

[Run]
Filename: "{app}\LarpOptimized.exe"; Description: "Abrir LarpOptimized"; Flags: nowait postinstall skipifsilent
; Tras actualizar desde el navegador (/relaunch=1) se vuelve a abrir.
Filename: "{app}\LarpOptimized.exe"; Flags: nowait; Check: ShouldRelaunch

[Code]
function ShouldRelaunch: Boolean;
begin
  Result := ExpandConstant('{param:relaunch|0}') = '1';
end;
