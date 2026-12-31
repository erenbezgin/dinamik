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
UsePreviousTasks=no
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
tr.Banners=Windows'un kendi bildirim balonlarını gizle, bildirimler yalnızca adada görünsün%n(kaldırınca eski ayarların geri gelir)
en.Banners=Hide Windows' own notification banners, so notifications appear only in the island%n(uninstalling restores your previous settings)
tr.Launch=Dinamik'i başlat
en.Launch=Start Dinamik

[Tasks]
Name: "startup"; Description: "{cm:Startup}"
Name: "banners"; Description: "{cm:Banners}"

[Files]
Source: "..\dist\app\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{userprograms}\Dinamik"; Filename: "{app}\Dinamik.exe"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Dinamik"; ValueData: """{app}\Dinamik.exe"""; Tasks: startup
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Dinamik"; Flags: deletevalue; Tasks: not startup
Root: HKCU; Subkey: "Software\Dinamik"; ValueType: dword; ValueName: "HideWindowsBanners"; ValueData: 1; Tasks: banners
Root: HKCU; Subkey: "Software\Dinamik"; ValueType: dword; ValueName: "HideWindowsBanners"; ValueData: 0; Tasks: not banners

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

{ An update keeps what is set now, which may have been changed in the app since the last install. }
procedure CurPageChanged(CurPageID: Integer);
var Hide: Cardinal;
begin
  if (CurPageID <> wpSelectTasks) or not FileExists(ExpandConstant('{app}\Dinamik.exe')) then Exit;
  if not RegValueExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Dinamik') then WizardSelectTasks('!startup');
  if RegQueryDWordValue(HKCU, 'Software\Dinamik', 'HideWindowsBanners', Hide) and (Hide = 0) then WizardSelectTasks('!banners');
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var Code: Integer;
begin
  if Step = usUninstall then
  begin
    StopRunningCopy;
    if Exec(ExpandConstant('{app}\Dinamik.exe'), '--restore-banners', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0) then
      RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Dinamik');
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Dinamik');
  end;
end;
