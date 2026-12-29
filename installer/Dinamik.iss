; Per-user installer: no administrator rights needed. Built by build.ps1.
#define Version GetVersionNumbersString("..\dist\app\Dinamik.exe")
#define ShortVersion Copy(Version, 1, RPos(".", Version) - 1)

[Setup]
AppId={{7D1B0E5C-3C0B-4C55-9B7C-0E6D1B6B7A11}
AppName=Dinamik
AppVersion={#ShortVersion}
AppPublisher=Dinamik
DefaultDirName={localappdata}\Programs\Dinamik
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\dist
OutputBaseFilename=Dinamik-Setup-{#ShortVersion}
SetupIconFile=..\src\Dinamik\Assets\Dinamik.ico
UninstallDisplayIcon={app}\Dinamik.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
tr.Startup=Windows ile başlat
en.Startup=Start with Windows
tr.Launch=Dinamik'i başlat
en.Launch=Start Dinamik

[Tasks]
Name: "startup"; Description: "{cm:Startup}"

[Files]
Source: "..\dist\app\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{userprograms}\Dinamik"; Filename: "{app}\Dinamik.exe"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Dinamik"; ValueData: """{app}\Dinamik.exe"""; Tasks: startup

[Run]
Filename: "{app}\Dinamik.exe"; Description: "{cm:Launch}"; Flags: nowait postinstall

[Code]
procedure StopRunningCopy;
var Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM Dinamik.exe /F', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(400);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopRunningCopy;
  Result := '';
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if Step = usUninstall then
  begin
    StopRunningCopy;
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Dinamik');
  end;
end;
