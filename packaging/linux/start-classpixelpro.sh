#!/bin/bash
# ClassPixelPro Linux 启动脚本
# 用法：./start-classpixelpro.sh （或由桌面 .desktop 入口调用）
# 兼容：银河麒麟 V10 SP1+ / 统信 UOS / Ubuntu 20.04+ / Debian 11+（x86_64 与 arm64）

# 解析符号链接到真实路径：通过 /usr/bin/classpixelpro（deb 安装的软链入口）调用时
# BASH_SOURCE 指向链接本身，直接取 dirname 会落到 /usr/bin 导致找不到应用文件
SELF="$(readlink -f "${BASH_SOURCE[0]}")"
SCRIPT_DIR="$(cd "$(dirname "$SELF")" && pwd)"
cd "$SCRIPT_DIR"

# .NET 运行时 native 库目录
export LD_LIBRARY_PATH="$SCRIPT_DIR:${LD_LIBRARY_PATH:-}"

# 无 GPU 环境（如虚拟机/部分国产显卡）可尝试软件渲染：
# export CLASSPIXELPRO_SOFTWARE_RENDER=1

chmod +x "./ClassPixelPro.Desktop" 2>/dev/null
exec "./ClassPixelPro.Desktop" "$@"
