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
DefaultDirName={localappdata}\Programs\WTSkinManager.WinUI
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
ShowLanguageDialog=no
LanguageDetectionMethod=uilanguage
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
UninstallDisplayIcon={app}\{#AppExe}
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
zh.OldFolder=此目录包含旧版程序。请选择独立的 WinUI 3 安装目录。
en.OldFolder=This folder contains the previous application. Choose a separate WinUI 3 folder.
zh.Running=请先关闭此目录中的 WinUI 3 程序。
en.Running=Close the WinUI 3 application in this folder before continuing.

[Tasks]
Name: desktopicon; Description: "{cm:DesktopShortcut}"; Flags: unchecked

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Excludes: "*.pdb,vehicles.zip,settings.ini"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\NOTICE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\USER_AGREEMENT.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:StartApp}"; Flags: nowait postinstall skipifsilent

[Code]
#define WinUIRegistry "Software\Microsoft\Windows\CurrentVersion\Uninstall\{E6D1A0DF-8DC5-4D92-A5A6-489613AC891D}_is1"
var
  UpdateDate: String;
  FromLegacy: Boolean;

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

function InitializeSetup(): Boolean;
var
  Source, Marker, InstalledDir, InstalledExe: String;
  InstalledVersion, SetupVersion: Int64;
  ResultCode: Integer;
begin
  Result := True;
  Source := ExpandConstant('{srcexe}');
  Marker := AddBackslash(ExtractFileDir(Source)) + 'installed-release.ini';
  FromLegacy := FileExists(Marker);
  if not FromLegacy then
    Marker := AddBackslash(ExtractFileDir(Source)) + 'ready.ini';
  if not FileExists(Marker) then Exit;
  if ReadMarker(Marker, 'version') <> '{#AppVersion}' then Exit;
  if CompareText(ReadMarker(Marker, 'sha256'), GetSHA256OfFile(Source)) <> 0 then Exit;
  UpdateDate := ReadMarker(Marker, 'publishedAt');
  if (Length(UpdateDate) > 36) or (Pos('T', UpdateDate) = 0) then UpdateDate := '';
  if not FromLegacy then Exit;

  // The 3.9.36 updater replaces the old executable with this installer.
  // On later starts, forward the existing shortcut to the installed WinUI app.
  if not RegQueryStringValue(HKCU, '{#WinUIRegistry}', 'InstallLocation', InstalledDir) then Exit;
  InstalledExe := AddBackslash(InstalledDir) + '{#AppExe}';
  if not FileExists(InstalledExe) then Exit;
  if not GetPackedVersion(InstalledExe, InstalledVersion) then Exit;
  if not StrToVersion('{#AppVersion}', SetupVersion) then Exit;
  if ComparePackedVersion(InstalledVersion, SetupVersion) < 0 then Exit;
  Result := not Exec(InstalledExe, '', InstalledDir, SW_SHOWNORMAL, ewNoWait, ResultCode);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Path, Contents: String;
begin
  if (CurStep <> ssPostInstall) or (UpdateDate = '') then Exit;
  Path := ExpandConstant('{app}\installed-release.ini');
  Contents := 'version={#AppVersion}' + #13#10 + 'publishedAt=' + UpdateDate + #13#10 +
    'sha256=' + GetSHA256OfFile(ExpandConstant('{app}\{#AppExe}')) + #13#10;
  if not SaveStringToFile(Path, Contents, False) then Log('Could not save the publication date.');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Exe: String;
  Stream: TFileStream;
begin
  Result := '';
  if FileExists(ExpandConstant('{app}\WTSkinManager.exe')) then
  begin
    Result := CustomMessage('OldFolder');
    Exit;
  end;
  Exe := ExpandConstant('{app}\{#AppExe}');
  if FileExists(Exe) then
  begin
    try
      Stream := TFileStream.Create(Exe, fmOpenRead or fmShareExclusive);
      Stream.Free;
    except
      Result := CustomMessage('Running');
    end;
  end;
end;
