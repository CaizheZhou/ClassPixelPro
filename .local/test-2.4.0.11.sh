#!/bin/bash
# ClassPixelPro 2.4.0.11 deb 实测脚本（麒麟 V10 SP1）
# 用法：bash /home/zcz/test-2.4.0.11.sh <deb绝对路径>
set -u
DEB="$1"
PASS=0; FAIL=0
ok(){ echo "PASS: $1"; PASS=$((PASS+1)); }
bad(){ echo "FAIL: $1"; FAIL=$((FAIL+1)); }

echo "== 1. 安装 2.4.0.11 deb =="
echo zhou0812 | sudo -S dpkg -i "$DEB" >/tmp/dpkg.log 2>&1 \
  && ok "dpkg -i 成功" || { bad "dpkg -i 失败（见 /tmp/dpkg.log）"; tail -20 /tmp/dpkg.log; }

echo "== 2. 版本确认 =="
v=$(dpkg-query -W -f='${Version}' classpixelpro 2>/dev/null)
[ "$v" = "2.4.0.11" ] && ok "deb 版本 $v" || bad "deb 版本=$v"

echo "== 3. 结构确认 =="
[ -f /opt/ClassPixelPro/ClassPixelPro ] && ok "Launcher 存在" || bad "Launcher 缺失"
[ -d /opt/ClassPixelPro/app-2.4.0.11-0 ] && ok "版本目录 app-2.4.0.11-0" || bad "版本目录缺失"
[ "$(cat /opt/ClassPixelPro/PackageType 2>/dev/null)" = "deb" ] && ok "PackageType=deb" || bad "PackageType=$(cat /opt/ClassPixelPro/PackageType 2>/dev/null)"

echo "== 4. 图标确认（旧 md5=6ae8dea2f717a8d430443c720d98a69e）=="
h128=$(md5sum /usr/share/icons/hicolor/128x128/apps/classpixelpro.png 2>/dev/null | cut -d' ' -f1)
pix=$(md5sum /usr/share/pixmaps/classpixelpro.png 2>/dev/null | cut -d' ' -f1)
app=$(md5sum /opt/ClassPixelPro/app-2.4.0.11-0/Assets/FreedesktopIcons/AppLogo@128w.png 2>/dev/null | cut -d' ' -f1)
echo "  hicolor=$h128"; echo "  pixmaps=$pix"; echo "  in-app =$app"
[ "$h128" = "910b1b3cfe8d8509cef7bc86402fa5f5" ] && ok "hicolor 图标已换新" || bad "hicolor 图标=$h128"
[ "$pix" = "910b1b3cfe8d8509cef7bc86402fa5f5" ] && ok "pixmaps 图标已装（安装器窗口图标）" || bad "pixmaps=$pix"
[ "$app" = "910b1b3cfe8d8509cef7bc86402fa5f5" ] && ok "应用内 FreedesktopIcons 已换新" || bad "应用内图标=$app"

echo "== 5. 安装目录所有权（应用内更新需要写）=="
owner=$(stat -c '%U' /opt/ClassPixelPro)
[ "$owner" = "zcz" ] && ok "/opt/ClassPixelPro 属于 $owner" || bad "/opt/ClassPixelPro 属于 $owner（postinst chown 未生效）"

echo "== 6. 权限写测试（模拟更新部署）=="
touch /opt/ClassPixelPro/.wtest 2>/dev/null && { ok "安装目录可写（部署可行）"; rm -f /opt/ClassPixelPro/.wtest; } || bad "安装目录不可写"

echo "== 7. 桌面入口 =="
[ -f /usr/share/applications/cn.classpixelpro.app.desktop ] && ok "菜单 .desktop 存在" || bad "菜单 .desktop 缺失"
grep -q "^Icon=classpixelpro" /usr/share/applications/cn.classpixelpro.app.desktop && ok "菜单 Icon=classpixelpro" || bad "菜单 Icon 异常"

echo "== 8. 启动链 =="
timeout 25 /opt/ClassPixelPro/start-classpixelpro.sh >/tmp/app.log 2>&1 &
APP_PID=$!
sleep 12
pgrep -f "ClassPixelPro.Desktop" >/dev/null && ok "应用进程已起（ClassPixelPro.Desktop）" || bad "应用进程未起（/tmp/app.log 末 10 行见下）"
pkill -f "ClassPixelPro.Desktop" 2>/dev/null; pkill -f "/opt/ClassPixelPro" 2>/dev/null
sleep 1

echo "== 结果：PASS=$PASS FAIL=$FAIL =="
[ $FAIL -eq 0 ] && echo ALL-PASS || echo HAS-FAILURES
