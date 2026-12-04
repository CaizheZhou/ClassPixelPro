; ClassPixelPro Windows 安装向导（Inno Setup 6/7）
; 完整安装体验：语言选择 → GPL-3.0 许可协议 → 组件/任务选择 → 安装 → .NET 运行时自动部署
; 用户级安装（无需管理员）：默认装到 %LocalAppData%\ClassPixelPro，不影响便携自更新机制
; CI 调用：ISCC setup.iss /DDistDir=<abs> /DAppVersion=2.4.0.9
; 注意：①iss 不支持行尾续行，每个条目必须单行 ②文件必须带 UTF-8 BOM（中文）

#define AppName "ClassPixelPro"
#define AppPublisher "ClassPixelPro Project"
#define AppURL "https://class.imzcz.cn"
#ifndef AppVersion
#define AppVersion "0.0.0"
#endif
#ifndef DistDir
#define DistDir "ci-dist"
#endif

[Setup]
AppId={{7E1F4C5A-9B2D-4E8A-A6C3-51C4A9E2F30B}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}
DefaultDirName={localappdata}\{#AppName}
DirExistsWarning=no
AppendDefaultDirName=no
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
OutputDir={#DistDir}
#ifndef ArchSuffix
#define ArchSuffix "x64"
#endif
OutputBaseFilename=ClassPixelPro_{#AppVersion}_windows-{#ArchSuffix}-setup
Compression=lzma2/max
SolidCompression=yes
#ifndef ArchIsArm64
ArchitecturesInstallIn64BitMode=x64compatible
#else
ArchitecturesInstallIn64BitMode=arm64
#endif
UninstallDisplayIcon={app}\ClassPixelPro.exe
SetupIconFile=..\..\ClassPixelPro\Assets\AppLogo.ico
WizardStyle=modern
WizardResizable=yes
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=yes
LicenseFile=..\..\ClassPixelPro\Assets\LICENSE.txt

[Languages]
Name: "chinesesimplified"; MessagesFile: "Languages\ChineseSimplified.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
chinesesimplified.AdditionalTasks=附加任务
chinesesimplified.DesktopIcon=创建桌面快捷方式(&D)
chinesesimplified.Autostart=开机自动启动 ClassPixelPro(&S)
chinesesimplified.LaunchAfter=安装完成后启动 %1(&L)
chinesesimplified.DotNetMissing=检测到本机缺少 .NET 8 桌面运行时（ClassPixelPro 运行必需）。%n%n点击「是」自动下载并安装（约 55MB，需联网）；%n点击「否」跳过（应用可能无法启动，可稍后手动安装）。
chinesesimplified.DotNetDownloadFail=.NET 运行时自动安装失败：%n%n%1%n%n请手动下载安装 .NET 8 Desktop Runtime (x64) 后重试。
chinesesimplified.DotNetInstalling=正在安装 .NET 8 桌面运行时，请稍候…
chinesesimplified.UninstallKeepDataTitle=保留用户数据？
chinesesimplified.UninstallKeepDataAsk=是否保留课表、设置等用户数据？%n%n选择「是」：保留数据（重装后可继续使用）%n选择「否」：彻底删除全部数据
english.AdditionalTasks=Additional Tasks
english.DesktopIcon=Create a &desktop shortcut
english.Autostart=Start ClassPixelPro automatically at Windows startup (&S)
english.LaunchAfter=&Launch %1 after installation
english.DotNetMissing=.NET 8 Desktop Runtime is required but not detected.%n%nClick "Yes" to download and install it automatically (~55MB, internet required);%nclick "No" to skip (the app may fail to start).
english.DotNetDownloadFail=Automatic .NET installation failed:%n%n%1%n%nPlease install .NET 8 Desktop Runtime (x64) manually.
english.DotNetInstalling=Installing .NET 8 Desktop Runtime…
english.UninstallKeepDataTitle=Keep user data?
english.UninstallKeepDataAsk=Keep schedules and settings (user data)?%n%n"Yes": keep data (available after reinstall)%n"No": remove everything

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; GroupDescription: "{cm:AdditionalTasks}"
Name: "autostart"; Description: "{cm:Autostart}"; GroupDescription: "{cm:AdditionalTasks}"; Flags: unchecked

[Files]
; 应用全部文件（pack.ps1 组装的便携目录内容，不含 data 运行时数据）
Source: "{#DistDir}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
; 安装形态标记：覆盖便携包自带的 folder 标记。应用据此走 installer 数据目录
; （%AppData%\ClassPixelPro\Data）并启用应用内自动更新（AllowedPackageTypes 含 installer）。
; 更新部署只替换版本目录 app-* 与 Launcher，不重装安装器，安装形态标记保持不变。
Source: "PackageType.installer"; DestDir: "{app}"; DestName: "PackageType"; Flags: ignoreversion

[Icons]
; 快捷方式必须指向 Launcher（ClassPixelPro.exe）：Launcher 按 .current 选择最新版本目录，
; 自动更新后无需修改快捷方式即可启动新版本（指向 Desktop.exe 会固定在旧版本目录）
Name: "{userdesktop}\{#AppName}"; Filename: "{app}\ClassPixelPro.exe"; WorkingDir: "{app}"; Tasks: desktopicon
Name: "{userstartmenu}\{#AppName}\{#AppName}"; Filename: "{app}\ClassPixelPro.exe"; WorkingDir: "{app}"
Name: "{userstartmenu}\{#AppName}\Uninstall {#AppName}"; Filename: "{uninstallexe}"

[Registry]
; 开机自启（仅勾选时写入 HKCU，无需管理员；卸载时自动清除）
; 必须指向 Launcher（ClassPixelPro.exe）：指向 Desktop.exe 会固定在安装时的版本目录，更新后自启动拉起旧版本
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#AppName}"; ValueData: """{app}\ClassPixelPro.exe"""; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\ClassPixelPro.exe"; WorkingDir: "{app}"; Description: "{cm:LaunchAfter,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{cmd}"; Parameters: "/C taskkill /IM ClassPixelPro.Desktop.exe /F 2>nul & taskkill /IM ClassPixelPro.exe /F 2>nul & exit 0"; RunOnceId: "KillApp"; Flags: runhidden

[UninstallDelete]
; 清理 Launcher 维护的版本目录联接（app-current 指向应用目录内部，不会被卸载器当作安装文件删除）
Type: filesandordirs; Name: "{app}\app-current"

[Code]
const
  DotNet8DesktopUrl = 'https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/8.0.21/windowsdesktop-runtime-8.0.21-win-x64.exe';
  DotNetRegKey = 'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App';

// 检测 .NET 8 桌面运行时是否已安装（读注册表版本，回退探测运行时目录）
function DotNet8DesktopInstalled(): Boolean;
var
  installedVer: String;
begin
  Result := False;
  try
    if RegQueryStringValue(HKLM, DotNetRegKey, 'Version', installedVer) then
    begin
      Log('Desktop runtime registry version: ' + installedVer);
      // .NET 运行时向后兼容：8.0 目标可由 8.x/9.x/10.x 运行
      Result := (Copy(installedVer, 1, 2) = '8.') or (Copy(installedVer, 1, 2) = '9.') or (Copy(installedVer, 1, 2) = '10.');
      if Result then Exit;
    end;
  except
  end;
  try
    Result := DirExists(ExpandConstant('{pf}\dotnet\shared\Microsoft.WindowsDesktop.App\8.')) or
              DirExists(ExpandConstant('{pf}\dotnet\shared\Microsoft.WindowsDesktop.App\9.')) or
              DirExists(ExpandConstant('{pf}\dotnet\shared\Microsoft.WindowsDesktop.App\10.'));
  except
    Result := False;
  end;
end;

// UTF-16LE Base64（PowerShell -EncodedCommand 要求的编码）；Inno 无内置 Base64，手写标准表
function ToBase64Utf16(const S: String): String;
var
  ByteArray: array of Byte;
  i, n: Integer;
  v: Cardinal;
  Chars: String;
begin
  Chars := 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/';
  SetLength(ByteArray, Length(S) * 2);
  for i := 1 to Length(S) do
  begin
    ByteArray[(i - 1) * 2] := Ord(S[i]) mod 256;
    ByteArray[(i - 1) * 2 + 1] := Ord(S[i]) div 256;
  end;
  n := GetArrayLength(ByteArray);
  Result := '';
  i := 0;
  while i < n do
  begin
    v := ByteArray[i] * $10000;
    if i + 1 < n then v := v + ByteArray[i + 1] * $100;
    if i + 2 < n then v := v + ByteArray[i + 2];
    Result := Result + Chars[(v shr 18) mod 64 + 1] + Chars[(v shr 12) mod 64 + 1];
    if i + 1 < n then Result := Result + Chars[(v shr 6) mod 64 + 1] else Result := Result + '=';
    if i + 2 < n then Result := Result + Chars[v mod 64 + 1] else Result := Result + '=';
    i := i + 3;
  end;
end;
// 下载 .NET 运行时（用系统自带 PowerShell Invoke-WebRequest，不依赖第三方下载插件）。
// 用 -EncodedCommand 传 Base64 命令：此前用 -Command "..." 嵌套双引号，内层引号被命令行
// 解析剥掉，{tmp} 路径含空格（中文用户名等）时 PowerShell 直接 ParserError → 必现「下载失败」。
function DownloadDotNet(const Url, DestFile: String): Boolean;
var
  resultCode: Integer;
  psCmd: String;
  b64: String;
begin
  Result := False;
  try
    psCmd := '[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; ' +
             '$ProgressPreference = "SilentlyContinue"; ' +
             'Invoke-WebRequest -Uri "' + Url + '" -OutFile "' + DestFile + '" -UseBasicParsing';
    b64 := ToBase64Utf16(psCmd);
    Exec(ExpandConstant('{powershell}'), '-NoProfile -ExecutionPolicy Bypass -EncodedCommand ' + b64,
         '', SW_HIDE, ewWaitUntilTerminated, resultCode);
    Result := (resultCode = 0) and FileExists(DestFile);
  except
    Result := False;
  end;
end;


// 下载并静默安装 .NET 8 桌面运行时（需联网；官方安装器全自动模式）
function InstallDotNet(): Boolean;
var
  tmpPath: String;
  resultCode: Integer;
  errText: String;
begin
  Result := False;
  tmpPath := ExpandConstant('{tmp}\windowsdesktop-runtime-8-win-x64.exe');
  errText := '';
  try
    if DownloadDotNet(DotNet8DesktopUrl, tmpPath) then
    begin
      Exec(tmpPath, '/install /quiet /norestart', '', SW_SHOW, ewWaitUntilTerminated, resultCode);
      // 0 = 成功；3010 = 成功需重启
      Result := (resultCode = 0) or (resultCode = 3010);
      if not Result then
        errText := 'exit code ' + IntToStr(resultCode);
    end
    else
      errText := 'download failed';
  except
    errText := GetExceptionMessage;
  end;
  if not Result then
    MsgBox(ExpandConstant('{cm:DotNetDownloadFail,' + errText + '}'), mbCriticalError, MB_OK);
end;

// 安装开始前：检测 .NET，缺失时询问并自动安装
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
  begin
    if not DotNet8DesktopInstalled() then
    begin
      if MsgBox(ExpandConstant('{cm:DotNetMissing}'), mbConfirmation, MB_YESNO) = IDYES then
        InstallDotNet();
    end;
  end;
end;

// 卸载：询问是否保留用户数据（data 目录）
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  dataDir: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    dataDir := ExpandConstant('{app}\data');
    if DirExists(dataDir) then
    begin
      if MsgBox(ExpandConstant('{cm:UninstallKeepDataTitle}') + '#13#10#13#10' + ExpandConstant('{cm:UninstallKeepDataAsk}'),
                mbConfirmation, MB_YESNO) = IDNO then
        DelTree(dataDir, True, True, True);
    end;
  end;
end;

// 就绪页摘要：显示已选任务
function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
var
  s: String;
begin
  s := '';
  if IsTaskSelected('desktopicon') then
    s := s + MemoTasksInfo + ExpandConstant('{cm:DesktopIcon}') + NewLine;
  if IsTaskSelected('autostart') then
    s := s + MemoTasksInfo + ExpandConstant('{cm:Autostart}') + NewLine;
  Result := s;
end;
