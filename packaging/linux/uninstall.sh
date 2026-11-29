#!/bin/bash
# ClassPixelPro Linux 卸载脚本
# 用法：sudo ./uninstall.sh [--purge]
#   --purge  额外删除 /opt/ClassPixelPro/data 用户数据（默认保留）
set -e

APP_ID="cn.classpixelpro.app"
APP_NAME="ClassPixelPro"
APP_DIR="/opt/ClassPixelPro"
PURGE=false
for arg in "$@"; do
    case "$arg" in --purge) PURGE=true ;; esac
done

if [ "$(id -u)" -ne 0 ]; then
    echo "请用 sudo 运行：sudo ./uninstall.sh"
    exit 1
fi

echo "==> 停止运行中的 $APP_NAME"
pkill -f "$APP_DIR" 2>/dev/null || pkill -f "ClassPixelPro.Desktop" 2>/dev/null || true
sleep 1

echo "==> 删除应用菜单项与图标"
rm -f "/usr/share/applications/$APP_ID.desktop"
rm -f /usr/share/icons/hicolor/128x128/apps/classpixelpro.png

# 删除各用户桌面上的快捷方式与自启动项
for home in /home/* /root; do
    [ -d "$home" ] || continue
    find "$home" -maxdepth 2 \( -name "$APP_NAME.desktop" -o -name "$APP_ID.desktop" \) \
        \( -path "*/Desktop/*" -o -path "*/桌面/*" -o -path "*/autostart/*" \) -delete 2>/dev/null || true
done

command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database >/dev/null 2>&1 || true

echo "==> 删除程序目录 $APP_DIR"
if [ "$PURGE" = true ]; then
    rm -rf "$APP_DIR"
    echo "    已删除全部文件（含 data 用户数据）"
else
    find "$APP_DIR" -mindepth 1 -maxdepth 1 ! -name data ! -name uninstall.sh -exec rm -rf {} +
    echo "    已删除程序文件；data 用户数据保留在 $APP_DIR/data"
    echo "    彻底清除：sudo $APP_DIR/uninstall.sh --purge"
fi

echo "==> 卸载完成。"
