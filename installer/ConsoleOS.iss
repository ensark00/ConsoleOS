; Optional Inno Setup script for maintainers building a single-binary installer wrapper.
; Native ConsoleOS.Setup.exe is built directly via ConsoleOS.Setup.csproj.

[Setup]
AppName=ConsoleOS
AppVersion=1.0.0
AppPublisher=ConsoleOS Open Source
DefaultDirName={localappdata}\Programs\ConsoleOS
DefaultGroupName=ConsoleOS
PrivilegesRequired=lowest
OutputDir=..\dist
OutputBaseFilename=ConsoleOS-InnoSetup-win-x64
SetupIconFile=..\src\ConsoleOS.App\Assets\ConsoleOS.ico
Compression=lzma
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
Name: "autostart"; Description: "Start ConsoleOS automatically when signing in to Windows"; Flags: unchecked

[Files]
Source: "..\dist\ConsoleOS-Portable-win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\ConsoleOS"; Filename: "{app}\ConsoleOS.exe"
Name: "{autodesktop}\ConsoleOS"; Filename: "{app}\ConsoleOS.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ConsoleOS"; ValueData: """{app}\ConsoleOS.exe"" --autostart"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\ConsoleOS.exe"; Description: "{cm:LaunchProgram,ConsoleOS}"; Flags: nowait postinstall skipifsilent
