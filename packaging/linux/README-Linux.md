# ClassPixelPro Linux（含国产麒麟/UOS）运行说明

## 系统要求

| 项目 | 要求 |
|---|---|
| 架构 | x86_64 或 arm64（飞腾/鲲鹏等国产 CPU） |
| 系统 | 银河麒麟 V10 SP1+ / 统信 UOS / Ubuntu 20.04+ / Debian 11+（glibc ≥ 2.28） |
| 桌面 | X11 或 Wayland（UKUI / MATE / GNOME / DDE 均可） |
| 依赖库 | `libicu`（一般系统自带）；缺失时执行下方安装命令 |

## 安装与运行

```bash
# 1. 解压发布包
unzip ClassPixelPro_<版本>_linux-x64.zip -d ClassPixelPro
cd ClassPixelPro

# 2. 赋予执行权限
chmod +x ClassPixelPro.Desktop start-classpixelpro.sh

# 3. 若缺少 libicu（报错提示 libc6 或 ICU 相关）
#    麒麟/UOS（apt 系）：
sudo apt install -y libicu70    # Ubuntu 22.04 为 libicu70，麒麟 V10 为 libicu66/70 按提示
#    CentOS/openEuler（yum 系）：
# sudo yum install -y libicu

# 4. 启动
./start-classpixelpro.sh
```

## 桌面快捷方式（可选）

把 `classpixelpro.desktop` 复制到桌面或应用菜单：

```bash
mkdir -p ~/.local/share/applications
cp classpixelpro.desktop ~/.local/share/applications/
# 并把其中路径改为实际解压路径
```

## 功能说明（Linux 与 Windows 的差异）

| 功能 | Linux 状态 |
|---|---|
| 课表显示 / 集控同步 / 时间校准 | ✅ 完整支持 |
| 通知提醒 / 语音播报（在线 TTS） | ✅ 完整支持 |
| 考试模式（临时课表/静音） | ✅ 完整支持 |
| 摄像头拍照 / 计划录像 | ✅ 支持（V4L2 摄像头；录像为 mp4v 编码，浏览器播放需注意兼容性） |
| 人脸考勤（YuNet 检测 + SFace 识别） | ✅ 支持（模型与 Windows 共用，摄像头依赖同上） |
| 远程监控（截屏/音频回传） | ⚠️ 部分支持（依赖桌面环境，UKUI/GNOME 走 PipeWire 截屏） |
| Windows 防火墙自动放行 | ➖ 不需要（Linux 无此机制） |

## 常见问题

1. **启动报 `libhostfxr.so` 或 ICU 相关错误**：安装依赖库（见上文），或改用 self-contained 发布包（本包已内置 .NET 运行时，一般无需额外安装）。
2. **黑屏 / 渲染异常**：尝试软件渲染——编辑 `start-classpixelpro.sh` 取消 `CLASSPIXELPRO_SOFTWARE_RENDER=1` 的注释。
3. **Wayland 下窗口置顶/停靠行为异常**：优先使用 X11 会话登录（登录界面切换会话类型）。
4. **麒麟安全中心（kylin-sec）拦截**：首次运行若被拦截，选择「允许」并加入信任列表。
