#!/bin/bash
# ClassPixelPro Linux 一键安装脚本（便携 zip 内置）
# 用法：sudo ./install.sh [--autostart]
#   --autostart  为当前用户（sudo 调用者）创建开机自启动项
# 安装内容：应用到 /opt/ClassPixelPro，注册应用菜单与图标，创建桌面快捷方式，
#          并将应用标记为 deb（系统安装）形态——应用内的快捷方式操作随之走系统目录。
set -e

APP_ID="cn.classpixelpro.app"
APP_NAME="ClassPixelPro"
APP_DIR="/opt/ClassPixelPro"
SRC_DIR="$(cd "$(dirname "$0")" && pwd)"
AUTOSTART=false
for arg in "$@"; do
    case "$arg" in
        --autostart) AUTOSTART=true ;;
    esac
done

if [ "$(id -u)" -ne 0 ]; then
    echo "请用 sudo 运行：sudo ./install.sh"
    exit 1
fi

echo "==> 安装 $APP_NAME 到 $APP_DIR"
mkdir -p "$APP_DIR"
# 复制应用文件（保留已存在的 data/ 用户数据）
find "$SRC_DIR" -mindepth 1 -maxdepth 1 \
    ! -name install.sh ! -name uninstall.sh ! -name data \
    -exec cp -rf {} "$APP_DIR/" \;
[ -d "$SRC_DIR/data" ] && cp -rn "$SRC_DIR/data" "$APP_DIR/" 2>/dev/null || true
mkdir -p "$APP_DIR/data"

chmod +x "$APP_DIR/ClassPixelPro" "$APP_DIR/start-classpixelpro.sh" 2>/dev/null || true

# 应用内自动更新需要写安装目录（创建版本目录、更新 Launcher）；数据在用户家目录，不受影响
if [ -n "$SUDO_USER" ] && [ "$SUDO_USER" != "root" ]; then
    chown -R "$SUDO_USER" "$APP_DIR"
fi
for d in "$APP_DIR"/app-*/; do
    [ -f "$d/ClassPixelPro.Desktop" ] && chmod +x "$d/ClassPixelPro.Desktop" 2>/dev/null || true
done
# 系统安装形态标记：应用内快捷方式操作走系统目录（见 ShortcutHelpers）
echo -n "deb" > "$APP_DIR/PackageType"

echo "==> 注册应用菜单与图标"
cat > "/usr/share/applications/$APP_ID.desktop" <<EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=$APP_NAME
Comment=跨平台课表信息显示工具
Comment[zh_CN]=适用于班级多媒体屏幕的课表信息显示工具
Exec=$APP_DIR/start-classpixelpro.sh
Icon=classpixelpro
Terminal=false
Categories=Education;Utility;
StartupWMClass=$APP_NAME
EOF

# 图标：优先用包内 FreeDesktop 图标，回退通用 Logo
ICON_SRC=""
for c in "$SRC_DIR/Assets/FreedesktopIcons/AppLogo@128w.png" "$SRC_DIR/Assets/AppLogo.png"; do
    [ -f "$c" ] && ICON_SRC="$c" && break
done
if [ -n "$ICON_SRC" ]; then
    mkdir -p /usr/share/icons/hicolor/128x128/apps
    cp -f "$ICON_SRC" /usr/share/icons/hicolor/128x128/apps/classpixelpro.png
fi

# 桌面快捷方式（当前 sudo 调用者的桌面；sudo 下 xdg-user-dir 以 root 运行不可信，
# 直接按用户家目录的常见桌面目录名探测，并以 user-dirs.dirs 配置兜底）
if [ -n "$SUDO_USER" ]; then
    USER_HOME=$(getent passwd "$SUDO_USER" | cut -d: -f6)
    DESKTOP_DIR=""
    for c in "$USER_HOME/桌面" "$USER_HOME/Desktop"; do
        [ -d "$c" ] && DESKTOP_DIR="$c" && break
    done
    if [ -z "$DESKTOP_DIR" ] && [ -f "$USER_HOME/.config/user-dirs.dirs" ]; then
        cfg=$(grep -E "^XDG_DESKTOP_DIR" "$USER_HOME/.config/user-dirs.dirs" | head -1 | cut -d= -f2 | tr -d '"')
        [ -n "$cfg" ] && [ -d "$USER_HOME/$cfg" ] && DESKTOP_DIR="$USER_HOME/$cfg"
    fi
    if [ -n "$DESKTOP_DIR" ]; then
        sed "s|^Exec=.*|Exec=$APP_DIR/start-classpixelpro.sh|" "/usr/share/applications/$APP_ID.desktop" \
            > "$DESKTOP_DIR/$APP_NAME.desktop"
        chown "$SUDO_USER":"$SUDO_USER" "$DESKTOP_DIR/$APP_NAME.desktop" 2>/dev/null || true
        echo "==> 已创建桌面快捷方式：$DESKTOP_DIR/$APP_NAME.desktop"
    else
        echo "==> 未找到桌面目录，跳过桌面快捷方式（可用应用菜单启动）"
    fi
fi

# 开机自启动（XDG autostart，当前 sudo 调用者）
if [ "$AUTOSTART" = true ] && [ -n "$SUDO_USER" ]; then
    USER_HOME=$(getent passwd "$SUDO_USER" | cut -d: -f6)
    mkdir -p "$USER_HOME/.config/autostart"
    cat > "$USER_HOME/.config/autostart/$APP_ID.desktop" <<EOF
[Desktop Entry]
Type=Application
Name=$APP_NAME
Exec=$APP_DIR/start-classpixelpro.sh
Terminal=false
X-GNOME-Autostart-enabled=true
EOF
    chown -R "$SUDO_USER":"$SUDO_USER" "$USER_HOME/.config/autostart" 2>/dev/null || true
    echo "==> 已创建开机自启动项：$USER_HOME/.config/autostart/$APP_ID.desktop"
fi

# 卸载脚本随包
cp -f "$SRC_DIR/uninstall.sh" "$APP_DIR/uninstall.sh" 2>/dev/null || true
chmod +x "$APP_DIR/uninstall.sh" 2>/dev/null || true

command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database >/dev/null 2>&1 || true
command -v gtk-update-icon-cache >/dev/null 2>&1 && gtk-update-icon-cache -f /usr/share/icons/hicolor >/dev/null 2>&1 || true

echo "==> 安装完成。"
echo "    应用目录：$APP_DIR"
echo "    启动方式：应用菜单搜索 ClassPixelPro / 桌面快捷方式 / $APP_DIR/start-classpixelpro.sh"
[ "$AUTOSTART" = true ] || echo "    开机自启：sudo $APP_DIR/install.sh --autostart 可随时开启"
echo "    卸载方式：sudo $APP_DIR/uninstall.sh"
