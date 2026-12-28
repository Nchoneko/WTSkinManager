#ifndef AppVersion
  #error "Pass the package.json version as /DAppVersion"
#endif
#define AppName "WTSkinManager WinUI 3"
#define AppExe "WTSkinManager.WinUI.exe"
#ifndef Payload
  #define Payload "..\out\winui-install\payload"
#endif

[Setup]
AppId={{E6D1A0DF-8DC5-4D92-A5A6-489613AC891D}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Nchoneko
AppPublisherURL=https://github.com/Nchoneko/WTSkinManager
DefaultDirName={code:DefaultInstallDir}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
ShowLanguageDialog=no
LanguageDetectionMethod=uilanguage
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
UninstallDisplayIcon={app}\app\{#AppExe}
SetupIconFile=..\assets\icons\app.ico
OutputDir=..\out\winui-install
OutputBaseFilename=WTSkinManager-WinUI3-Setup-v{#AppVersion}-x64
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
RestartApplications=no
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup
VersionInfoCompany=Nchoneko

[Languages]
Name: "zh"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
zh.DesktopShortcut=创建桌面快捷方式
en.DesktopShortcut=Create a desktop shortcut
zh.StartApp=启动战雷涂装管理器 WinUI 3
en.StartApp=Launch WTSkinManager WinUI 3
zh.OldFolder=无法确认此目录中的旧版程序。请选择已安装的战雷涂装管理器目录或空目录。
en.OldFolder=This folder could not be verified. Choose an existing WTSkinManager installation or an empty folder.
zh.FolderConflict=此目录中已有其他程序的 app 文件夹，请选择其他安装目录。
en.FolderConflict=The app folder already exists. Choose a different installation folder.
zh.BackupFailed=无法备份旧版程序，安装已停止。请检查磁盘空间和写入权限。
en.BackupFailed=Could not back up the old application. Check disk space and permissions.
zh.Running=管理器仍在运行或安装文件被占用。请等待操作完成，关闭管理器后重试。
en.Running=The manager is still running or files are in use. Wait for operations to finish, close the manager and retry.

[Tasks]
Name: desktopicon; Description: "{cm:DesktopShortcut}"; Flags: unchecked

[Files]
Source: "{#Payload}\SetupGuard.exe"; DestDir: "{app}\app"; Flags: ignoreversion
Source: "flat-v1.0.0.1.sha256"; Flags: dontcopy
Source: "{#Payload}\*"; DestDir: "{app}\app"; Excludes: "SetupGuard.exe,*.pdb,vehicles.zip,settings.ini"; Flags: ignoreversion recursesubdirs createallsubdirs
; Keep the old shortcut working by using the installer as the forwarding entry point.
Source: "{srcexe}"; DestDir: "{app}"; DestName: "WTSkinManager.exe"; Flags: external ignoreversion; Check: ReplaceLegacy
Source: "..\LICENSE"; DestDir: "{app}\app\Licenses"; Flags: ignoreversion
Source: "..\NOTICE"; DestDir: "{app}\app\Licenses"; Flags: ignoreversion
Source: "..\USER_AGREEMENT.md"; DestDir: "{app}\app\Licenses"; Flags: ignoreversion

[UninstallDelete]
Type: files; Name: "{app}\app\installed-release.ini"
Type: dirifempty; Name: "{app}\app"

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\WTSkinManager.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\WTSkinManager.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\app\{#AppExe}"; Description: "{cm:StartApp}"; Flags: nowait postinstall skipifsilent

[Code]
#define WinUIRegistry "Software\Microsoft\Windows\CurrentVersion\Uninstall\{E6D1A0DF-8DC5-4D92-A5A6-489613AC891D}_is1"
var
  UpdateDate: String;
  InstallAlias, FlatUpgrade: Boolean;

function ReadMarker(const Path, Key: String): String;
var
  Lines: TArrayOfString;
  Index: Integer;
begin
  Result := '';
  if not LoadStringsFromFile(Path, Lines) then Exit;
  for Index := 0 to GetArrayLength(Lines) - 1 do
    if Pos(Key + '=', Lines[Index]) = 1 then
    begin
      Result := Trim(Copy(Lines[Index], Length(Key) + 2, MaxInt));
      Exit;
    end;
end;

function IsLegacyDir(const Dir: String): Boolean;
var
  Folder, Marker, Version: String;
begin
  Result := False;
  if (Length(Dir) < 4) or (Copy(Dir, 2, 2) <> ':\') then Exit;
  Folder := AddBackslash(ExpandFileName(Dir));
  Marker := Folder + 'install-info.ini';
  if not FileExists(Folder + 'installed.flag') or not FileExists(Folder + 'settings.ini') then Exit;
  if CompareText(AddBackslash(ReadMarker(Marker, 'InstallDir')), Folder) <> 0 then Exit;
  Result := GetVersionNumbersString(Folder + 'WTSkinManager.exe', Version);
end;

function DefaultInstallDir(Param: String): String;
var
  Dir: String;
begin
  Result := ExpandConstant('{localappdata}\Programs\WTSkinManager.WinUI');
  Dir := ReadMarker(ExpandConstant('{localappdata}\WTSkinManager\install-info.ini'), 'InstallDir');
  if IsLegacyDir(Dir) then Result := Dir
  else if IsLegacyDir(ExpandConstant('{localappdata}\Programs\WTSkinManager')) then
    Result := ExpandConstant('{localappdata}\Programs\WTSkinManager');
end;

function ReplaceLegacy(): Boolean;
begin
  Result := InstallAlias;
end;

function RegisteredHere(const Folder: String): Boolean;
var
  Dir: String;
begin
  Result := RegQueryStringValue(HKCU, '{#WinUIRegistry}', 'InstallLocation', Dir) and
    (CompareText(AddBackslash(Dir), AddBackslash(Folder)) = 0);
end;

function InitializeSetup(): Boolean;
var
  Source, Marker, InstalledDir, InstalledExe: String;
  InstalledVersion, SetupVersion: Int64;
  ResultCode: Integer;
begin
  Result := True;
  Source := ExpandConstant('{srcexe}');
  InstalledDir := ExtractFileDir(Source);
  Marker := AddBackslash(InstalledDir) + 'app\installed-release.ini';
  if (CompareText(ExtractFileName(Source), 'WTSkinManager.exe') = 0) and
     RegisteredHere(InstalledDir) and FileExists(Marker) then
  begin
    InstalledExe := AddBackslash(InstalledDir) + 'app\{#AppExe}';
    if not FileExists(InstalledExe) then Exit;
    if CompareText(ReadMarker(Marker, 'sha256'), GetSHA256OfFile(InstalledExe)) <> 0 then Exit;
    if not GetPackedVersion(InstalledExe, InstalledVersion) then Exit;
    if not StrToVersion('{#AppVersion}', SetupVersion) then Exit;
    if ComparePackedVersion(InstalledVersion, SetupVersion) < 0 then Exit;
    Result := not Exec(InstalledExe, '', ExtractFileDir(InstalledExe), SW_SHOWNORMAL, ewNoWait, ResultCode);
    Exit;
  end;

  // The legacy updater records the installer hash before launching the setup.
  Marker := AddBackslash(InstalledDir) + 'installed-release.ini';
  if not FileExists(Marker) then Marker := AddBackslash(InstalledDir) + 'ready.ini';
  if not FileExists(Marker) then Exit;
  if ReadMarker(Marker, 'version') <> '{#AppVersion}' then Exit;
  if CompareText(ReadMarker(Marker, 'sha256'), GetSHA256OfFile(Source)) <> 0 then Exit;
  UpdateDate := ReadMarker(Marker, 'publishedAt');
  if (Length(UpdateDate) > 36) or (Pos('T', UpdateDate) = 0) then UpdateDate := '';
end;

procedure RemoveFlatRuntime();
var
  Lines: TArrayOfString;
  FileName, Folder: String;
  I: Integer;
begin
  // Only clean files matching the shipped flat layout, including language resources.
  ExtractTemporaryFile('flat-v1.0.0.1.sha256');
  if not LoadStringsFromFile(ExpandConstant('{tmp}\flat-v1.0.0.1.sha256'), Lines) then Exit;
  for I := 0 to GetArrayLength(Lines) - 1 do
  begin
    FileName := ExpandConstant('{app}\') + Copy(Lines[I], 67, MaxInt);
    if not FileExists(FileName) then Continue;
    if CompareText(GetSHA256OfFile(FileName), Copy(Lines[I], 1, 64)) <> 0 then Continue;
    if not DeleteFile(FileName) then Continue;
    Folder := ExtractFileDir(FileName);
    while (CompareText(Folder, ExpandConstant('{app}')) <> 0) and RemoveDir(Folder) do
      Folder := ExtractFileDir(Folder);
  end;
end;

procedure MoveData();
var
  Names: TArrayOfString;
  Root, Data, Name: String;
  I, J: Integer;
begin
  Root := ExpandConstant('{app}\');
  Data := Root + 'data\';
  if not FileExists(Root + 'settings.ini') or DirExists(Data) or
     FileExists(Root + 'pending-operation.json') then Exit;
  if not RegisteredHere(ExpandConstant('{app}')) or not CreateDir(Data) then Exit;
  Names := ['install-info.ini', 'installed.flag', 'installed-release.ini', 'history.ini', 'notes-seen.ini', 'shortnames.ini', 'shortnames_unmatched.txt',
    'unmatched.txt', 'vehicles.zip', 'vehicles.zip.bak', 'assets', 'cache', 'logs', 'backups',
    'voice-packs', 'voice-disabled', 'recovery', 'settings.ini'];
  for I := 0 to GetArrayLength(Names) - 1 do
  begin
    Name := Names[I];
    if not FileExists(Root + Name) and not DirExists(Root + Name) then Continue;
    if RenameFile(Root + Name, Data + Name) then Continue;
    Log('Could not migrate ' + Name + '; restoring the old layout.');
    for J := I - 1 downto 0 do
      if FileExists(Data + Names[J]) or DirExists(Data + Names[J]) then
        if not RenameFile(Data + Names[J], Root + Names[J]) then Log('Restore failed: ' + Names[J]);
    RemoveDir(Data);
    Exit;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Path, Contents: String;
begin
  if CurStep <> ssPostInstall then Exit;
  Path := ExpandConstant('{app}\app\installed-release.ini');
  Contents := 'version={#AppVersion}' + #13#10 + 'publishedAt=' + UpdateDate + #13#10 +
    'sha256=' + GetSHA256OfFile(ExpandConstant('{app}\app\{#AppExe}')) + #13#10;
  if not SaveStringToFile(Path, Contents, False) then RaiseException(CustomMessage('BackupFailed'));
  if FlatUpgrade then
  begin
    try
      RemoveFlatRuntime();
    except
      Log('Old runtime cleanup stopped: ' + GetExceptionMessage);
    end;
  end;
  MoveData();
end;

function IsAvailable(const Path: String): Boolean;
var
  Stream: TFileStream;
begin
  Result := True;
  if not FileExists(Path) then Exit;
  try
    Stream := TFileStream.Create(Path, fmOpenRead or fmShareExclusive);
    Stream.Free;
  except
    Result := False;
  end;
end;

function CloseManagers(const Folder: String; Legacy: Boolean): Boolean;
var
  Mode: String;
  Code: Integer;
begin
  Result := False;
  if Legacy then Mode := 'legacy' else Mode := 'check';
  try
    if not FileExists(ExpandConstant('{tmp}\SetupGuard.exe')) then
      ExtractTemporaryFile('SetupGuard.exe');
    if Exec(ExpandConstant('{tmp}\SetupGuard.exe'), Mode + ' "' + RemoveBackslashUnlessRoot(Folder) + '"',
            ExpandConstant('{tmp}'), SW_HIDE, ewWaitUntilTerminated, Code) then
      Result := Code = 0;
  except
    Log(GetExceptionMessage);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Legacy, Backup, Hash: String;
begin
  Result := '';
  InstallAlias := True;
  if DirExists(ExpandConstant('{app}\app')) and
     (not RegisteredHere(ExpandConstant('{app}')) or not FileExists(ExpandConstant('{app}\app\installed-release.ini'))) then
  begin
    Result := CustomMessage('FolderConflict');
    Exit;
  end;
  FlatUpgrade := RegisteredHere(ExpandConstant('{app}')) and FileExists(ExpandConstant('{app}\{#AppExe}'));
  Legacy := ExpandConstant('{app}\WTSkinManager.exe');
  if FileExists(Legacy) and not RegisteredHere(ExpandConstant('{app}')) and not IsLegacyDir(ExpandConstant('{app}')) then
  begin
    Result := CustomMessage('OldFolder');
    Exit;
  end;
  if RegisteredHere(ExpandConstant('{app}')) or IsLegacyDir(ExpandConstant('{app}')) then
  begin
    if not CloseManagers(ExpandConstant('{app}'), IsLegacyDir(ExpandConstant('{app}')) and
       (CompareText(Legacy, ExpandConstant('{srcexe}')) <> 0)) then
    begin
      Result := CustomMessage('Running');
      Exit;
    end;
  end;
  if not IsAvailable(ExpandConstant('{app}\{#AppExe}')) or
     not IsAvailable(ExpandConstant('{app}\app\{#AppExe}')) or
     not IsAvailable(ExpandConstant('{app}\app\clrjit.dll')) or
     not IsAvailable(ExpandConstant('{app}\app\coreclr.dll')) then
  begin
    Result := CustomMessage('Running');
    Exit;
  end;
  if not FileExists(Legacy) then Exit;
  // The legacy updater can start the installer from the old executable path.
  if CompareText(Legacy, ExpandConstant('{srcexe}')) = 0 then
  begin
    InstallAlias := False;
    Exit;
  end;
  if not IsAvailable(Legacy) then
  begin
    Result := CustomMessage('Running');
    Exit;
  end;
  Result := CustomMessage('BackupFailed');
  Hash := GetSHA256OfFile(Legacy);
  Backup := ExpandConstant('{localappdata}\WTSkinManager\backups\') + Hash;
  if not ForceDirectories(Backup) then Exit;
  Backup := Backup + '\WTSkinManager.exe';
  if not FileExists(Backup) and not FileCopy(Legacy, Backup, True) then Exit;
  if CompareText(GetSHA256OfFile(Backup), Hash) <> 0 then Exit;
  Result := '';
end;
