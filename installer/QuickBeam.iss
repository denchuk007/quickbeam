#define MyAppName "QuickBeam"
#define MyAppVersion "1.3.6"
#define MyAppPublisher "QuickBeam"
#define MyAppExeName "QuickBeam.exe"

[Setup]
AppId={{8F3B4A7E-1E5D-4C2B-9D8F-2B9E4E7F1C3A}
AppName={#MyAppName}
AppVerName={#MyAppName} ({#MyAppVersion})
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
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
english.TaskContextMenu=Add "Send file via QuickBeam" to Explorer context menu
russian.TaskContextMenu=Добавить «Отправить файл через QuickBeam» в меню Проводника
english.TaskAutostart=Launch with Windows (minimized to tray)
russian.TaskAutostart=Запускать вместе с Windows (в системный трей)
english.TaskDesktopIcon=Create a desktop shortcut
russian.TaskDesktopIcon=Создать ярлык на рабочем столе
english.TaskFirewallPublic=Allow QuickBeam on Public networks (cafes, airports)
russian.TaskFirewallPublic=Разрешить QuickBeam в общественных (Public) сетях
english.LaunchApp=Launch QuickBeam
russian.LaunchApp=Запустить QuickBeam

[Tasks]
Name: "contextmenu"; Description: "{cm:TaskContextMenu}"; Flags: checkedonce
Name: "autostart"; Description: "{cm:TaskAutostart}"; Flags: checkedonce
Name: "desktopicon"; Description: "{cm:TaskDesktopIcon}"; Flags: unchecked
Name: "firewallpublic"; Description: "{cm:TaskFirewallPublic}"; Flags: unchecked; Check: IsAdminInstallMode

[Files]
Source: "..\dist\windows\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Classes\*\shell\QuickBeam"; ValueType: string; ValueName: ""; ValueData: "Send file via QuickBeam"; Tasks: contextmenu; Languages: english; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\*\shell\QuickBeam"; ValueType: string; ValueName: ""; ValueData: "Отправить файл через QuickBeam"; Tasks: contextmenu; Languages: russian; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\*\shell\QuickBeam"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#MyAppExeName}"",0"; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Classes\*\shell\QuickBeam\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --send ""%1"""; Tasks: contextmenu
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "QuickBeam"; ValueData: """{app}\{#MyAppExeName}"" --tray"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
; Clean up previous rules (including Windows auto-generated Block rule named "QuickBeam")
; because explicit Block rules always override Allow rules in Windows Defender Firewall.
Filename: "netsh"; Parameters: "advfirewall firewall delete rule name=""QuickBeam"""; Flags: runhidden waituntilterminated; Check: IsAdminInstallMode
Filename: "netsh"; Parameters: "advfirewall firewall delete rule name=""QuickBeam TCP 45679"""; Flags: runhidden waituntilterminated; Check: IsAdminInstallMode
Filename: "netsh"; Parameters: "advfirewall firewall delete rule name=""QuickBeam UDP 45678"""; Flags: runhidden waituntilterminated; Check: IsAdminInstallMode
Filename: "netsh"; Parameters: "advfirewall firewall delete rule name=""QuickBeam TCP 45679 (Public)"""; Flags: runhidden waituntilterminated; Check: IsAdminInstallMode
Filename: "netsh"; Parameters: "advfirewall firewall delete rule name=""QuickBeam UDP 45678 (Public)"""; Flags: runhidden waituntilterminated; Check: IsAdminInstallMode
; Default: allow on Private (home/work) networks only
Filename: "netsh"; Parameters: "advfirewall firewall add rule name=""QuickBeam TCP 45679"" dir=in action=allow protocol=TCP localport=45679 profile=private"; Flags: runhidden waituntilterminated; Check: IsAdminInstallMode
Filename: "netsh"; Parameters: "advfirewall firewall add rule name=""QuickBeam UDP 45678"" dir=in action=allow protocol=UDP localport=45678 profile=private"; Flags: runhidden waituntilterminated; Check: IsAdminInstallMode
; Optional: allow on Public networks only if user explicitly checked the box
Filename: "netsh"; Parameters: "advfirewall firewall add rule name=""QuickBeam TCP 45679 (Public)"" dir=in action=allow protocol=TCP localport=45679 profile=public"; Flags: runhidden waituntilterminated; Tasks: firewallpublic; Check: IsAdminInstallMode
Filename: "netsh"; Parameters: "advfirewall firewall add rule name=""QuickBeam UDP 45678 (Public)"" dir=in action=allow protocol=UDP localport=45678 profile=public"; Flags: runhidden waituntilterminated; Tasks: firewallpublic; Check: IsAdminInstallMode
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "netsh"; Parameters: "advfirewall firewall delete rule name=""QuickBeam TCP 45679"""; Flags: runhidden waituntilterminated; RunOnceId: "DelQBTcp"; Check: IsAdminInstallMode
Filename: "netsh"; Parameters: "advfirewall firewall delete rule name=""QuickBeam UDP 45678"""; Flags: runhidden waituntilterminated; RunOnceId: "DelQBUdp"; Check: IsAdminInstallMode
Filename: "netsh"; Parameters: "advfirewall firewall delete rule name=""QuickBeam TCP 45679 (Public)"""; Flags: runhidden waituntilterminated; RunOnceId: "DelQBTcpPub"; Check: IsAdminInstallMode
Filename: "netsh"; Parameters: "advfirewall firewall delete rule name=""QuickBeam UDP 45678 (Public)"""; Flags: runhidden waituntilterminated; RunOnceId: "DelQBUdpPub"; Check: IsAdminInstallMode
