; ChiyuriPlayer Windows installer
#define MyAppName "ChiyuriPlayer"
#ifndef MyAppVersion
  #define MyAppVersion "0.1.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\win-x64"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts"
#endif

[Setup]
AppId={{B1E4D80E-6F97-4D47-91D1-8C45A2A8D211}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=jugg037
DefaultDirName={autopf}\ChiyuriPlayer
DefaultGroupName=ChiyuriPlayer
UninstallDisplayIcon={app}\ChiyuriPlayer.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
OutputDir={#OutputDir}
OutputBaseFilename=ChiyuriPlayer-Setup-{#MyAppVersion}-win-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительные ярлыки:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\ChiyuriPlayer"; Filename: "{app}\ChiyuriPlayer.exe"
Name: "{autodesktop}\ChiyuriPlayer"; Filename: "{app}\ChiyuriPlayer.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ChiyuriPlayer.exe"; Description: "Запустить ChiyuriPlayer"; Flags: postinstall nowait skipifsilent
