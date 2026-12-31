; Inno Setup Script for ClipboardManager
; Build from CI with:
;   iscc /DAppVersion=1.0.0 /DAppTag=v1.0.0 installer/ClipboardManager.iss

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#ifndef AppTag
  #define AppTag "v1.0.0"
#endif

#define AppName "ClipboardManager"
#define AppDisplayName "Clipboard Manager"
#define AppPublisher "Bencyo"
#define AppURL "https://github.com/bencyo/ClipboardManager"
#define AppExeName "ClipboardManager.exe"
#define SourceDir "..\publish\self-contained-x64"
#define OutputDir "..\dist"

[Setup]
AppId={{179B5982-E063-4550-B052-1D7808B02F22}
AppName={#AppDisplayName}
AppVersion={#AppVersion}
AppVerName={#AppDisplayName} {#AppTag}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}
AppUpdatesURL={#AppURL}/releases
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppDisplayName}
AllowNoIcons=yes
LicenseFile=..\LICENSE
OutputDir={#OutputDir}
OutputBaseFilename={#AppName}-{#AppTag}-win-x64-setup
SetupIconFile=..\ClipboardManager\app.ico
UninstallDisplayIcon={app}\{#AppExeName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppDisplayName}"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppDisplayName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(AppDisplayName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
