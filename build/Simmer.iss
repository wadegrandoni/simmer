; Installer for Simmer. Built by Build-Installer.ps1, which passes AppVersion, SourceDir and OutputDir.

#define AppName "Simmer"
#define AppExe "Simmer.exe"

[Setup]
; Never change AppId: it is how Windows recognises an upgrade of the same app.
AppId={{8C1B6E0C-6D0E-4B0A-9C55-2F1E9A7D4B31}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
VersionInfoVersion={#AppVersion}
; Installs for the current user, so no administrator rights are needed.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
SetupIconFile=..\src\Simmer.UI.Wpf\Simmer.ico
UninstallDisplayIcon={app}\{#AppExe}
OutputDir={#OutputDir}
OutputBaseFilename=Simmer-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
LZMANumBlockThreads=4
WizardStyle=modern
CloseApplications=yes

[Tasks]
Name: desktopicon; Description: "Create a &desktop shortcut"

[InstallDelete]
; Models are replaced as whole folders, so an upgrade must not leave old ones behind.
Type: filesandordirs; Name: "{app}\Models"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "*.pdb,createdump.exe,\BuildHost-*,test_wavs"; Flags: recursesubdirs ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
; A clean copy of the sample stays with the app. The one in Documents is for practising: Split Second records
; into it, so never overwrite or remove it.
Source: "..\samples\*.NatFIS"; DestDir: "{app}\Samples"; Flags: ignoreversion
Source: "..\samples\*.NatFIS"; DestDir: "{userdocs}\Simmer"; Flags: onlyifdoesntexist uninsneveruninstall

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "Start {#AppName}"; Flags: nowait postinstall skipifsilent
