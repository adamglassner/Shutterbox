; Inno Setup script for ShutterHawk (Inno Setup 6.3 or newer)
; Build: run ..\build.ps1, or compile this file with ISCC.exe after publishing the exe.
;
; Installs to Program Files for all users by default (asks for administrator permission).
; The first page also offers "Install for me only", which needs no administrator rights.
;
; The Bytehawk Studio Launcher can run this setup silently:
;   ShutterHawk-<version>-Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /NOICONS /DIR="<folder>"

#define MyAppName "ShutterHawk"
#ifndef MyAppVersion
  #define MyAppVersion "0.1.0"
#endif
#define MyAppPublisher "Bytehawk Studio"
#define MyAppExeName "ShutterHawk.exe"
#define MyAppUrl "https://github.com/adamglassner/Shutterbox"
#ifndef PublishDir
  #define PublishDir "..\dist\publish"
#endif

[Setup]
AppId={{4B7D2E19-8C3A-4F61-A5E2-7D9C1B3F6A84}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppUrl}
AppSupportURL={#MyAppUrl}/issues
AppUpdatesURL={#MyAppUrl}/releases
AppCopyright=© 2026 {#MyAppPublisher}
VersionInfoVersion={#MyAppVersion}.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription={#MyAppName} Setup
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=commandline dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\dist
OutputBaseFilename=ShutterHawk-{#MyAppVersion}-Setup
SetupIconFile=..\assets\shutterhawk.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName} {#MyAppVersion}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
; Ask to close ShutterHawk if it's running (Windows Restart Manager)
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel1=Welcome to the [name/ver] Setup Wizard
FinishedHeadingLabel=[name/ver] is installed

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
; The icon is embedded in ShutterHawk.exe. /NOICONS (used by the Bytehawk Studio Launcher) skips the Start menu entry.
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "Photo organizer"; Check: not NoIconsRequested
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "Photo organizer"; Tasks: desktopicon

[InstallDelete]
; ShutterHawk was called Shutterbox before 0.7.0: remove the old program and shortcuts when updating
Type: files; Name: "{app}\Shutterbox.exe"
Type: files; Name: "{autoprograms}\Shutterbox.lnk"
Type: files; Name: "{autodesktop}\Shutterbox.lnk"

[Registry]
; ...and the old "Lock with Shutterbox" menu entries
Root: HKA; Subkey: "Software\Classes\SystemFileAssociations\image\shell\ShutterboxLock"; ValueType: none; Flags: deletekey
Root: HKA; Subkey: "Software\Classes\SystemFileAssociations\video\shell\ShutterboxLock"; ValueType: none; Flags: deletekey
; "Lock with ShutterHawk" when you right-click photos and videos in File Explorer (Windows 11: under "Show more options")
Root: HKA; Subkey: "Software\Classes\SystemFileAssociations\image\shell\ShutterHawkLock"; ValueType: string; ValueName: ""; ValueData: "Lock with ShutterHawk"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\SystemFileAssociations\image\shell\ShutterHawkLock"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#MyAppExeName}"",0"
Root: HKA; Subkey: "Software\Classes\SystemFileAssociations\image\shell\ShutterHawkLock\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --lock ""%1"""
Root: HKA; Subkey: "Software\Classes\SystemFileAssociations\video\shell\ShutterHawkLock"; ValueType: string; ValueName: ""; ValueData: "Lock with ShutterHawk"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\SystemFileAssociations\video\shell\ShutterHawkLock"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#MyAppExeName}"",0"
Root: HKA; Subkey: "Software\Classes\SystemFileAssociations\video\shell\ShutterHawkLock\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --lock ""%1"""

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

; No [UninstallDelete]: uninstalling removes the program and shortcuts.
; Your settings, library, albums and tags (%APPDATA%\ShutterHawk) and your photos are left alone.

[Code]
{ /NOICONS: the launcher installs ShutterHawk without Start menu entries. Inno Setup only honours it
  on the Start Menu folder page, which ShutterHawk doesn't show, so check the command line directly. }
function NoIconsRequested: Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/NOICONS') = 0 then
      Result := True;
end;
