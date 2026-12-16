; Inno Setup script for the Windows installer (TheBlueAce-Setup.exe).
; Build:  iscc installer\TheBlueAce.iss /DSourceDir=<folder with the Unity Windows build>

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\Build-win"
#endif
#ifndef OutDir
  #define OutDir ".."
#endif

[Setup]
AppId={{B7C41E52-9A3D-4F68-8E1B-2D5A0C96F3E7}
AppName=The Blue Ace
AppVersion={#AppVersion}
AppVerName=The Blue Ace {#AppVersion}
AppPublisher=WilBrown Creative
AppPublisherURL=https://wilbrown.net/theblueace/
AppSupportURL=https://github.com/willowbrown/TheBlueAce/issues
AppUpdatesURL=https://github.com/willowbrown/TheBlueAce/releases
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\The Blue Ace
DefaultGroupName=The Blue Ace
SetupIconFile=TheBlueAce.ico
WizardImageFile=wizard-large-100.bmp,wizard-large-125.bmp,wizard-large-150.bmp,wizard-large-200.bmp
WizardSmallImageFile=wizard-small-100.bmp,wizard-small-125.bmp,wizard-small-150.bmp,wizard-small-200.bmp
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutDir}
OutputBaseFilename=TheBlueAce-Setup
UninstallDisplayIcon={app}\TheBlueAce.exe
UninstallDisplayName=The Blue Ace
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; the Unity crash helper is no longer shipped; remove it when updating an older install
Type: files; Name: "{app}\UnityCrashHandler64.exe"
Type: files; Name: "{app}\UnityCrashHandler32.exe"

[Icons]
; Shortcuts start the game through cmd: a game started straight from a .lnk freezes during start-up (no window, only a background process).
Name: "{autoprograms}\The Blue Ace"; Filename: "{sys}\cmd.exe"; Parameters: "/c start """" ""{app}\TheBlueAce.exe"""; WorkingDir: "{app}"; IconFilename: "{app}\TheBlueAce.exe"; Flags: runminimized
Name: "{autodesktop}\The Blue Ace"; Filename: "{sys}\cmd.exe"; Parameters: "/c start """" ""{app}\TheBlueAce.exe"""; WorkingDir: "{app}"; IconFilename: "{app}\TheBlueAce.exe"; Flags: runminimized; Tasks: desktopicon

[Run]
Filename: "{app}\TheBlueAce.exe"; Description: "Start The Blue Ace"; Flags: nowait postinstall skipifsilent
