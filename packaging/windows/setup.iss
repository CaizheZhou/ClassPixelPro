; ClassPixelPro Windows 安装器（Inno Setup 6）
; 用户级安装（无需管理员）：默认装到 %LocalAppData%\ClassPixelPro，
; 保持便携自更新机制可用（Launcher 在安装目录内自行换版本目录），
; 卸载默认保留 data 用户数据。
; CI 调用：ISCC setup.iss /DDistDir=ci-dist /DAppVersion=2.4.0.3
; 注意：Inno 脚本不支持行尾续行，每个条目必须完整写在同一行。

#define AppName "ClassPixelPro"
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
DefaultDirName={localappdata}\{#AppName}
DirExistsWarning=no
AppendDefaultDirName=no
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
DisableDirPage=no
OutputDir={#DistDir}
OutputBaseFilename=ClassPixelPro_{#AppVersion}_windows-x64-setup
Compression=lzma2
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\ClassPixelPro.Desktop.exe
SetupIconFile=..\..\ClassPixelPro\Assets\AppLogo.ico
WizardStyle=modern
CloseApplications=force

[Files]
; 应用全部文件（pack.ps1 组装的便携目录内容，不含 data 运行时数据）
Source: "{#DistDir}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{userdesktop}\{#AppName}"; Filename: "{app}\ClassPixelPro.Desktop.exe"; WorkingDir: "{app}"
Name: "{userstartmenu}\{#AppName}\{#AppName}"; Filename: "{app}\ClassPixelPro.Desktop.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\ClassPixelPro.Desktop.exe"; WorkingDir: "{app}"; Description: "启动 {#AppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{cmd}"; Parameters: "/C taskkill /IM ClassPixelPro.Desktop.exe /F 2>nul & exit 0"; RunOnceId: "KillApp"; Flags: runhidden

[UninstallDelete]
; 清理 Launcher 维护的版本目录联接（app-current 指向应用目录内部，不会被卸载器当作安装文件删除）
Type: filesandordirs; Name: "{app}\app-current"
