using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ClassPixelPro.Services.RemoteMonitor;

/// <summary>
/// Linux 摄像头设备枚举：扫描 V4L2 设备节点（/dev/video*）取可用摄像头数量。
/// <para>
/// Linux 没有 Windows 那样的设备友好名称数据库；一个真实摄像头通常暴露为
/// 两个相邻的 video 节点（如 video0=采集、video1=元数据），只用偶数索引节点
/// 可避免把一个摄像头数成两个（OpenCV 的 V4L 后端打开奇数节点多半失败，
/// 但偶数节点探测才是可靠的"能不能出图"判据——枚举仅提供候选清单）。
/// 名称用 /sys/class/video4linux/videoN/card 里的真实卡名，读不到时拼占位符。
/// 麒麟 V10 / 统信 UOS / Ubuntu / Debian 均遵循该标准布局。
/// </para>
/// </summary>
public static class LinuxCameraEnumerator
{
    /// <summary>
    /// 枚举系统中当前存在的摄像头名称；失败返回空列表，调用方需回退到按索引探测。
    /// </summary>
    public static List<string> GetCameraNames()
    {
        var names = new List<string>();
        if (!OperatingSystem.IsLinux()) return names;

        try
        {
            // 先按 /sys/class/video4linux 的 card 名称取友好名（内核标准导出）
            var sysEntries = Directory.Exists("/sys/class/video4linux")
                ? Directory.GetDirectories("/sys/class/video4linux", "video*")
                    .OrderBy(p => p, StringComparer.Ordinal)
                    .ToList()
                : new List<string>();

            foreach (var dir in sysEntries)
            {
                var node = "/dev/" + Path.GetFileName(dir);
                // 只取偶数编号节点：奇数节点是元数据节点，不是可采集设备
                var index = ParseVideoIndex(node);
                if (index < 0 || index % 2 != 0) continue;
                if (!File.Exists(node)) continue;

                var card = TryReadCard(dir);
                if (!string.IsNullOrWhiteSpace(card) && !names.Contains(card))
                {
                    names.Add(card);
                }
                else if (!names.Contains(node))
                {
                    names.Add(node);
                }
            }

            // /sys 不可用（罕见）时直接扫 /dev/video* 偶数节点兜底
            if (names.Count == 0 && Directory.Exists("/dev"))
            {
                foreach (var dev in Directory.GetFiles("/dev", "video*").OrderBy(p => p, StringComparer.Ordinal))
                {
                    var index = ParseVideoIndex(dev);
                    if (index >= 0 && index % 2 == 0 && !names.Contains(dev))
                    {
                        names.Add(dev);
                    }
                }
            }
        }
        catch
        {
            // 枚举失败返回空列表，调用方回退为按索引探测
        }

        return names;
    }

    private static int ParseVideoIndex(string path)
    {
        var name = Path.GetFileName(path);
        var digits = name.Length > "video".Length ? name["video".Length..] : "";
        return int.TryParse(digits, out var i) ? i : -1;
    }

    private static string? TryReadCard(string sysDir)
    {
        try
        {
            var cardPath = Path.Combine(sysDir, "card");
            return File.Exists(cardPath) ? File.ReadAllText(cardPath).Trim() : null;
        }
        catch
        {
            return null;
        }
    }
}
