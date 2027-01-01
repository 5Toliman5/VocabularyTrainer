#ifndef AppVersion
  #error AppVersion must be supplied by the build script
#endif
#ifndef PublishDir
  #error PublishDir must be supplied by the build script
#endif
#ifndef OutputDir
  #error OutputDir must be supplied by the build script
#endif
#ifndef InstallerAppId
  #define InstallerAppId "VocabularyClub.Desktop.Offline.31A78268-D0BC-4B3A-977B-0782D6C1D042"
#endif
#ifndef OutputName
  #define OutputName "VocabularyTrainer-Offline-" + AppVersion + "-win-x64-setup"
#endif

[Setup]
AppId={#InstallerAppId}
AppName=Vocabulary Trainer Offline
AppVersion={#AppVersion}
AppPublisher=Vocabulary Trainer
DefaultDirName={localappdata}\Programs\VocabularyClub.Offline
DefaultGroupName=Vocabulary Trainer Offline
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.14393
OutputDir={#OutputDir}
OutputBaseFilename={#OutputName}
SetupIconFile=..\..\src\clients\app\VocabularyTrainer.Ui\Assets\icon.ico
UninstallDisplayIcon={app}\VocabularyTrainer.Desktop.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Vocabulary Trainer Offline"; Filename: "{app}\VocabularyTrainer.Desktop.exe"
Name: "{autodesktop}\Vocabulary Trainer Offline"; Filename: "{app}\VocabularyTrainer.Desktop.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\VocabularyTrainer.Desktop.exe"; Description: "{cm:LaunchProgram,Vocabulary Trainer Offline}"; Flags: nowait postinstall skipifsilent
