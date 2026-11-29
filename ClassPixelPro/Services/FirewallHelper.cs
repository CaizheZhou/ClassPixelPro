using System;
using System.Diagnostics;
using System.IO;

namespace ClassPixelPro.Services;

/// <summary>
/// Windows 防火墙手动放行（仅 Windows）。
/// <para>
/// 应用不再自动创建/修改任何防火墙规则：远程监控使用固定默认端口 41226，
/// 需要局域网直连（教师手机）时，用户在「设置 → 远程监控」中手动点击
/// 「放行防火墙」按钮（一次 UAC，按端口放行，与版本更新无关，一次永久生效）。
/// 未放行时功能不受影响，远程监控自动走 cloudflared Tunnel 中转。
/// </para>
/// </summary>
public static class FirewallHelper
{
    private const string RuleName = "ClassPixelPro 远程监控";

    /// <summary>远程监控服务的固定默认端口（与 RemoteMonitorService.MonitorPort 保持一致）。</summary>
    public const int DefaultMonitorPort = 41226;

    /// <summary>
    /// 以管理员权限重建「按端口」的入站规则（触发一次 UAC 提示）。
    /// 供设置页「放行防火墙」按钮在用户明确点击时调用。
    /// 端口规则不绑定程序路径，应用更新后依然有效。
    /// </summary>
    public static bool EnsureInboundRuleElevated(int port, out string message)
    {
        if (!OperatingSystem.IsWindows())
        {
            message = "仅 Windows 需要该操作";
            return false;
        }
        if (port <= 0) port = DefaultMonitorPort;

        var args = "netsh advfirewall firewall delete rule name=\"" + RuleName + "\" & "
                 + "netsh advfirewall firewall add rule name=\"" + RuleName + "\" dir=in action=allow "
                 + $"protocol=TCP localport={port} profile=any enable=yes";
        try
        {
            var psi = new ProcessStartInfo("cmd.exe", "/c " + args)
            {
                UseShellExecute = true,
                Verb = "runas",
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc == null)
            {
                message = "无法启动提权进程";
                return false;
            }
            proc.WaitForExit(30000);
            message = proc.ExitCode == 0
                ? $"防火墙已放行端口 {port}，局域网直连应可用"
                : "操作未完成（可能取消了 UAC 提示）";
            return proc.ExitCode == 0;
        }
        catch (Exception ex)
        {
            message = "提权失败：" + ex.Message;
            return false;
        }
    }
}
