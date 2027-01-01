#define MyAppName "QuickBeam"
#define MyAppVersion "1.1.2"
#define MyAppPublisher "QuickBeam"
#define MyAppExeName "QuickBeam.exe"

[Setup]
AppId={{8F3B4A7E-1E5D-4C2B-9D8F-2B9E4E7F1C3A}
AppName={#MyAppName}
AppVerName={#MyAppName} — Передача файлов ({#MyAppVersion})
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\dist
OutputBaseFilename=QuickBeam-Setup
SetupIconFile=..\windows\app.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "contextmenu"; Description: "Добавить «Отправить через QuickBeam» в меню Проводника"; Flags: checkedonce
Name: "autostart"; Description: "Запускать вместе с Windows (в системный трей)"; Flags: checkedonce
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; Flags: unchecked

[Files]
Source: "..\dist\windows\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Classes\*\shell\QuickBeam"; ValueType: string; ValueName: ""; ValueData: "Отправить файл через QuickBeam"; Tasks: contextmenu; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\*\shell\QuickBeam"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#MyAppExeName}"",0"; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\QuickBeam\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --send ""%1"""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "QuickBeam"; ValueData: """{app}\{#MyAppExeName}"" --tray"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "netsh"; Parameters: "advfirewall firewall add rule name=""QuickBeam TCP 45679"" dir=in action=allow protocol=TCP localport=45679 profile=private,public"; Flags: runhidden waituntilterminated; Check: IsAdminInstallMode
Filename: "netsh"; Parameters: "advfirewall firewall add rule name=""QuickBeam UDP 45678"" dir=in action=allow protocol=UDP localport=45678 profile=private,public"; Flags: runhidden waituntilterminated; Check: IsAdminInstallMode
Filename: "{app}\{#MyAppExeName}"; Description: "Launch QuickBeam"; Flags: nowait postinstall skipifsilent
