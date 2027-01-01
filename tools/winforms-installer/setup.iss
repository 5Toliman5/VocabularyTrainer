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
  #define InstallerAppId "VocabularyTrainer.WinForms.7A8485DC-4EB2-4AFA-AC57-331D220FA3E2"
#endif
#ifndef OutputName
  #define OutputName "VocabularyTrainer-WinForms-" + AppVersion + "-win-x64-setup"
#endif

[Setup]
AppId={#InstallerAppId}
AppName=Vocabulary Trainer
AppVersion={#AppVersion}
AppPublisher=Vocabulary Trainer
DefaultDirName={localappdata}\Programs\VocabularyTrainer.WinForms
DefaultGroupName=Vocabulary Trainer
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.14393
OutputDir={#OutputDir}
OutputBaseFilename={#OutputName}
SetupIconFile=..\..\src\clients\windows\VocabularyTrainer.WinForms\icon.ico
UninstallDisplayIcon={app}\VocabularyTrainer.WinForms.exe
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
Name: "{group}\Vocabulary Trainer"; Filename: "{app}\VocabularyTrainer.WinForms.exe"
Name: "{autodesktop}\Vocabulary Trainer"; Filename: "{app}\VocabularyTrainer.WinForms.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\VocabularyTrainer.WinForms.exe"; Description: "{cm:LaunchProgram,Vocabulary Trainer}"; Flags: nowait postinstall skipifsilent
