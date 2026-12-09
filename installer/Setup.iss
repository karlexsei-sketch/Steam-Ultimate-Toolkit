; Graphical, version-specific per-user installer for the verified distribution.
#ifndef Release
#error Release must be defined
#endif
#ifndef Payload
#error Payload must be defined
#endif
#ifndef OutputDir
#error OutputDir must be defined
#endif
[Setup]
AppId=SteamCardProfitScanner-{#Release}
AppName=Steam Ultimate Toolkit
AppVersion={#Release}
AppPublisher=Steam Ultimate Toolkit contributors
DefaultDirName={localappdata}\Programs\SteamCardProfitScanner\{#Release}
DisableDirPage=yes
DisableProgramGroupPage=yes
DefaultGroupName=Steam Ultimate Toolkit
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename=SteamCardProfitScanner-v{#Release}-Setup-win-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
Uninstallable=yes
UninstallDisplayIcon={app}\SteamCardProfitScanner.exe
AppMutex=Local\SteamCardProfitScanner-v130-main
CloseApplications=no
RestartApplications=no
DisableWelcomePage=no
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
[Files]
Source: "{#Payload}\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#Payload}\release-manifest.json"; DestDir: "{app}\release-docs"; Flags: ignoreversion
Source: "{#Payload}\*.md"; DestDir: "{app}\release-docs"; Flags: ignoreversion
Source: "{#Payload}\LICENSES\*"; DestDir: "{app}\release-docs\LICENSES"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{autoprograms}\Steam Ultimate Toolkit\Steam Ultimate Toolkit {#Release}"; Filename: "{app}\SteamCardProfitScanner.exe"
Name: "{autoprograms}\Steam Ultimate Toolkit\Uninstall {#Release}"; Filename: "{uninstallexe}"
[Code]
function GetFileAttributesW(lpFileName: string): LongWord;
  external 'GetFileAttributesW@kernel32 stdcall';
function IsReparsePoint(Path: string): Boolean;
var Attr: LongWord;
begin
  Attr := GetFileAttributesW(Path);
  Result := (Attr <> $FFFFFFFF) and ((Attr and $400) <> 0);
end;
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Root, Target: String;
begin
  Root := ExpandConstant('{localappdata}\Programs\SteamCardProfitScanner');
  Target := ExpandConstant('{app}');
  Result := '';
  if CompareText(Target, Root + '\{#Release}') <> 0 then
    Result := 'Unexpected installation path.'
  else if IsReparsePoint(Root) or IsReparsePoint(ExtractFileDir(Root)) or IsReparsePoint(Target) then
    Result := 'Installation path is a filesystem link.'
  else if DirExists(Target) or FileExists(Target) then
    Result := 'This version already exists. Uninstall that version first; your Steam profile is retained.';
end;
