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
AppPublisher=karlexsei-sketch aka Pzynex
DefaultDirName={localappdata}\Programs\SteamCardProfitScanner\{#Release}
DisableDirPage=no
UsePreviousAppDir=no
UsePreviousTasks=no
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
SetupIconFile=Toolkit.ico
UninstallDisplayIcon={app}\release-docs\Toolkit.ico
AppMutex=Local\SteamCardProfitScanner-v130-main
CloseApplications=no
RestartApplications=no
DisableWelcomePage=no
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
[Files]
Source: "Toolkit.ico"; DestDir: "{app}\release-docs"; Flags: ignoreversion
Source: "{#Payload}\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#Payload}\release-manifest.json"; DestDir: "{app}\release-docs"; Flags: ignoreversion
Source: "{#Payload}\*.md"; DestDir: "{app}\release-docs"; Flags: ignoreversion
Source: "{#Payload}\LICENSES\*"; DestDir: "{app}\release-docs\LICENSES"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{autoprograms}\Steam Ultimate Toolkit\Steam Ultimate Toolkit {#Release}"; Filename: "{app}\SteamCardProfitScanner.exe"; WorkingDir: "{app}"; IconFilename: "{app}\release-docs\Toolkit.ico"
Name: "{autodesktop}\Steam Ultimate Toolkit {#Release}"; Filename: "{app}\SteamCardProfitScanner.exe"; WorkingDir: "{app}"; IconFilename: "{app}\release-docs\Toolkit.ico"; Tasks: desktopicon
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
function SameOrBelow(Path, Base: String): Boolean;
begin
  Path := RemoveBackslashUnlessRoot(Path);
  Base := RemoveBackslashUnlessRoot(Base);
  Result := (CompareText(Path, Base) = 0) or
    (CompareText(Copy(Path, 1, Length(AddBackslash(Base))), AddBackslash(Base)) = 0);
end;
function ExistingDirectoryIsEmpty(Path: String): Boolean;
var FindRec: TFindRec;
begin
  Result := True;
  if FindFirst(AddBackslash(Path) + '*', FindRec) then
  begin
    try
      repeat
        if (FindRec.Name <> '.') and (FindRec.Name <> '..') then
        begin
          Result := False;
          Break;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end
  else
    Result := False;
end;
function PrepareToInstall(var NeedsRestart: Boolean): String;
var Target, Drive, Walk, Parent, Profile, WindowsDir: String;
begin
  Result := '';
  Target := RemoveBackslashUnlessRoot(ExpandFileName(ExpandConstant('{app}')));
  Drive := ExtractFileDrive(Target);
  Profile := ExpandFileName(ExpandConstant('{localappdata}\SteamCardProfitScanner'));
  WindowsDir := ExpandFileName(ExpandConstant('{win}'));
  if (Length(Drive) <> 2) or (Copy(Drive, 2, 1) <> ':') or
     (CompareText(Target, AddBackslash(Drive)) = 0) or
     (Pos(':', Copy(Target, 3, Length(Target))) > 0) then
  begin
    Result := 'Select a dedicated folder on a local disk.';
    Exit;
  end;
  if SameOrBelow(Target, Profile) or SameOrBelow(Profile, Target) or
     SameOrBelow(Target, WindowsDir) then
  begin
    Result := 'The installation folder must be separate from Windows and the Steam Toolkit profile.';
    Exit;
  end;
  Walk := Target;
  while Walk <> '' do
  begin
    if IsReparsePoint(Walk) or FileExists(Walk) then
    begin
      Result := 'The installation path contains a filesystem link or file.';
      Exit;
    end;
    Parent := ExtractFileDir(Walk);
    if CompareText(Parent, Walk) = 0 then Break;
    Walk := Parent;
  end;
  if RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\SteamCardProfitScanner-{#Release}_is1') then
  begin
    Result := 'Uninstall the previously installed copy of this version first. Your Steam profile is retained.';
    Exit;
  end;
  if DirExists(Target) and not ExistingDirectoryIsEmpty(Target) then
    Result := 'Select an empty or new folder. Existing files will not be overwritten.';
end;
