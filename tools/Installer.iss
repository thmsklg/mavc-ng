; The installer, MAVC-NG-Setup.exe. tools\Package.ps1 builds it from the same files as the release zip.
; It installs for the current user, so it needs no administrator rights and the app can update itself there.

#define AppName "MAVC-NG"
#define AppExe "MavcNg.exe"
#define RunKey "Software\Microsoft\Windows\CurrentVersion\Run"

[Setup]
; Installs over an older version need the same AppId. Windows lists the app under it (see InstalledEntry in the app).
AppId={#AppName}
AppName={#AppName}
AppVersion={#Version}
VersionInfoVersion={#Version}
AppPublisher=thmsklg
AppPublisherURL=https://github.com/thmsklg/mavc-ng
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DefaultDirName={autopf}\{#AppName}
; Always the same folder: uninstalling deletes all of it.
DisableDirPage=yes
UsePreviousAppDir=no
DisableProgramGroupPage=yes
; One click on Install, then the app opens (see [Run]).
DisableFinishedPage=yes
; The app holds this while it runs (MutexBase in App.xaml.cs), so its files are never replaced under it.
AppMutex={#AppName}-SingleInstance
CloseApplications=no
WizardStyle=modern dynamic
SetupIconFile=..\app\src\MavcNg.App\Resources\app-dark-green.ico
WizardSmallImageFile=..\assets\icon-light-green-256.png
WizardSmallImageFileDynamicDark=..\assets\icon-dark-green-256.png
OutputDir={#Output}
OutputBaseFilename={#AppName}-Setup
SolidCompression=yes

[Messages]
SetupAppRunningError=%1 is running.%n%nRight-click its icon next to the clock and choose Exit. Then click OK to go on.
UninstallAppRunningError=%1 is running.%n%nRight-click its icon next to the clock and choose Exit. Then click OK to go on.

[Files]
Source: "{#Files}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"

[Run]
Filename: "{app}\{#AppExe}"; Flags: nowait skipifsilent

[UninstallDelete]
; Files an update inside the app added, then the logs and the flash tool. The settings in Documents stay.
Type: filesandordirs; Name: "{app}"
Type: filesandordirs; Name: "{localappdata}\{#AppName}"

[Code]
function StartsWithWindows(var Command: String): Boolean;
begin
  Result := RegQueryStringValue(HKCU, '{#RunKey}', '{#AppName}', Command);
end;

{ "Start when Windows starts" may still point to a copy unpacked from the zip. }
procedure CurStepChanged(CurStep: TSetupStep);
var
  Command: String;
begin
  if (CurStep = ssPostInstall) and StartsWithWindows(Command) then
    RegWriteStringValue(HKCU, '{#RunKey}', '{#AppName}', ExpandConstant('"{app}\{#AppExe}" --minimized'));
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
begin
  if (CurUninstallStep = usPostUninstall) and StartsWithWindows(Command) and (Pos(Lowercase(ExpandConstant('{app}\')), Lowercase(Command)) > 0) then
    RegDeleteValue(HKCU, '{#RunKey}', '{#AppName}');
end;
