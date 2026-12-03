; Taskunja for Windows – installer (Inno Setup 6)
; Build:  iscc /DAppVersion=0.5.0 /DArch=x64 /DSourceDir=..\..\publish /DOutputDir=..\..\dist windows\installer\Taskunja.iss
;
; Installs per user without admin rights (Start menu entry, optional desktop icon and autostart,
; uninstaller). Users may switch to an all-users install in the first dialog.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef Arch
  #define Arch "x64"
#endif
#ifndef SourceDir
  #define SourceDir "..\..\publish"
#endif
#ifndef OutputDir
  #define OutputDir "..\..\dist"
#endif

[Setup]
AppId={{8C1F4A52-6B1E-4F7A-9D3B-7A51C0D3E7A1}
AppName=Taskunja
AppVersion={#AppVersion}
AppVerName=Taskunja {#AppVersion}
AppPublisher=Marvin Ramm
AppPublisherURL=https://github.com/marvinramm/taskunja
AppSupportURL=https://github.com/marvinramm/taskunja/issues
AppUpdatesURL=https://github.com/marvinramm/taskunja/releases
AppCopyright=© 2026 Marvin Ramm – Apache License 2.0
DefaultDirName={autopf}\Taskunja
DefaultGroupName=Taskunja
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
MinVersion=10.0.19041
OutputDir={#OutputDir}
OutputBaseFilename=Taskunja-Setup-{#Arch}-v{#AppVersion}
SetupIconFile=..\Taskunja.App\Assets\Taskunja.ico
UninstallDisplayIcon={app}\Taskunja.exe
UninstallDisplayName=Taskunja
WizardStyle=modern
Compression=lzma2/ultra64
SolidCompression=yes
LZMAUseSeparateProcess=yes
CloseApplications=yes
RestartApplications=no
LicenseFile=..\..\LICENSE
VersionInfoVersion={#AppVersion}
VersionInfoCompany=Marvin Ramm
VersionInfoDescription=Taskunja Setup
VersionInfoProductName=Taskunja

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "nl"; MessagesFile: "compiler:Languages\Dutch.isl"
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"

[CustomMessages]
en.Autostart=Start Taskunja with Windows (in the notification area)
de.Autostart=Taskunja mit Windows starten (im Infobereich)
es.Autostart=Iniciar Taskunja con Windows (en el área de notificación)
fr.Autostart=Démarrer Taskunja avec Windows (dans la zone de notification)
it.Autostart=Avvia Taskunja con Windows (nell'area di notifica)
nl.Autostart=Taskunja starten met Windows (in het systeemvak)
ptbr.Autostart=Iniciar o Taskunja com o Windows (na área de notificação)
pl.Autostart=Uruchamiaj Taskunja z systemem Windows (w zasobniku)

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "autostart"; Description: "{cm:Autostart}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Taskunja"; Filename: "{app}\Taskunja.exe"
Name: "{autodesktop}\Taskunja"; Filename: "{app}\Taskunja.exe"; Tasks: desktopicon

[Registry]
; Same entry the app writes for "Start with Windows" – removed again on uninstall.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Taskunja"; \
  ValueData: """{app}\Taskunja.exe"" --background"; Flags: uninsdeletevalue; Tasks: autostart
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "Taskunja"; Flags: uninsdeletevalue dontcreatekey

[Run]
Filename: "{app}\Taskunja.exe"; Description: "{cm:LaunchProgram,Taskunja}"; Flags: nowait postinstall skipifsilent
; In-app update (silent setup started by Taskunja with /RELAUNCH=1): start the new version again.
Filename: "{app}\Taskunja.exe"; Flags: nowait runasoriginaluser; Check: RelaunchAfterUpdate

[Code]
function RelaunchAfterUpdate: Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:RELAUNCH|0}') = '1');
end;

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM Taskunja.exe"; Flags: runhidden; RunOnceId: "StopTaskunja"
