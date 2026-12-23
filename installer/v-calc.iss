; ============================================================================
; v-calc Installer (Inno Setup 6)
;
; Wird normalerweise nicht direkt kompiliert, sondern ueber
; installer/build-installer.ps1 (setzt AppVersion/SourceDir per /D-Defines).
; Direktaufruf zum Testen:
;   ISCC.exe v-calc.iss /DAppVersion=1.0.0
; ============================================================================

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  ; Output von build-installer.ps1 (dotnet publish, Profil Release)
  #define SourceDir "..\Lueftungstool\Lueftungstool.Wpf\bin\Release\net8.0-windows\publish\win-x64"
#endif
#ifndef OutputDir
  #define OutputDir "output"
#endif

#define AppName "v-calc"
#define AppExeName "v-calc.exe"
#define AppPublisher "v-calc"
#define AppURL "https://v-calc.ch"

[Setup]
; AppId NIE aendern — identifiziert die Installation fuer Updates/Uninstall.
AppId={{8E3F2A41-7C5D-4B9A-9F26-D1E0C3A5B7F4}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}
AppUpdatesURL={#AppURL}
VersionInfoVersion={#AppVersion}

; Standard: Installation ohne Adminrechte ins Benutzerprofil (wie VS Code).
; Der Dialog erlaubt Admins weiterhin eine Fuer-alle-Benutzer-Installation.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}

ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

OutputDir={#OutputDir}
OutputBaseFilename=v-calc-setup-{#AppVersion}
SetupIconFile=..\Lueftungstool\Lueftungstool.Wpf\Assets\Icons\AppIcon.ico
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}

WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
; Laufende v-calc-Instanz beim Update sauber schliessen
CloseApplications=yes
RestartApplications=no
; .vcalc-Verknuepfung wird registriert
ChangesAssociations=yes

[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\{#AppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\README.txt"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "{#SourceDir}\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
; Beispielprojekte (optional vorhanden — siehe Lueftungstool.Wpf\Distribution\Beispiele)
Source: "..\Lueftungstool\Lueftungstool.Wpf\Distribution\Beispiele\*.vcalc"; DestDir: "{app}\Beispiele"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Registry]
; .vcalc-Dateiverknuepfung (HKA = HKLM bei Admin-Install, HKCU bei User-Install)
Root: HKA; Subkey: "Software\Classes\.vcalc"; ValueType: string; ValueName: ""; ValueData: "vcalc.Project"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.vcalc\OpenWithProgids"; ValueType: string; ValueName: "vcalc.Project"; ValueData: ""; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\vcalc.Project"; ValueType: string; ValueName: ""; ValueData: "v-calc Projekt"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\vcalc.Project\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExeName}"",0"
Root: HKA; Subkey: "Software\Classes\vcalc.Project\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExeName}"" ""%1"""
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExeName}\SupportedTypes"; ValueType: string; ValueName: ".vcalc"; ValueData: ""; Flags: uninsdeletekey

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Nichts aus dem Benutzerprofil loeschen — Einstellungen und Protokolle bleiben
; bewusst erhalten.
Type: filesandordirs; Name: "{app}\Beispiele"
