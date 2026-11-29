using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ClassPixelPro.Services;

/// <summary>
/// Windows 防火墙入站规则维护（仅 Windows）。
/// <para>
/// 远程监控的 HTTP/WS 服务监听 0.0.0.0，局域网其他设备（教师手机）要直连必须有一条
/// 允许入站的防火墙规则。历史方案按「程序路径」建规则，有两个致命缺陷：
/// 1) 自动更新换 app-&lt;版本&gt; 目录，路径一变规则失效，每次更新都要重新放行；
/// 2) 启动器用 app-current 目录联接固定路径启动，但 Windows 防火墙的弹窗判定
///    使用解析后的真实路径，与规则里的联接路径不匹配，照样弹窗。
/// 现方案：远程监控改用<b>固定默认端口</b>（41226，被占用时才回退随机端口并退回 Tunnel），
/// 规则按「端口」建立（不绑定程序路径），与版本更新完全无关——放行一次永久生效。
/// 需要管理员权限；无权限时静默失败并在日志中给出人工处理指引，不影响功能（可退回 Tunnel）。
/// </para>
/// </summary>
public static class FirewallHelper
{
    private const string RuleName = "ClassPixelPro 远程监控";

    /// <summary>远程监控服务的固定默认端口（与 RemoteMonitorService.MonitorPort 保持一致）。</summary>
    public const int DefaultMonitorPort = 41226;

    /// <summary>
    /// 为固定端口确保存在入站放行规则，并清理旧版本遗留的按路径规则。
    /// 在远程监控 HTTP 服务每次启动时调用；非管理员环境静默失败。
    /// </summary>
    public static void EnsureInboundRule(int port, Action<string>? log = null)
    {
        if (!OperatingSystem.IsWindows()) return;

        try
        {
            // 端口规则已存在 → 无需任何操作（绝大多数启动走这里）
            if (HasPortRule()) return;

            Run("netsh", "advfirewall firewall delete rule name=\"" + RuleName + "\"");
            var (exitCode, output) = Run("netsh", "advfirewall firewall add rule name=\"" + RuleName + "\" " +
                         "dir=in action=allow protocol=TCP localport=" + port + " profile=any enable=yes");
            // netsh 权限不足时返回非 0 退出码且不抛异常，必须显式检查，否则会误报成功
            log?.Invoke(exitCode == 0
                ? $"已更新防火墙入站规则：端口 {port}（不绑定程序路径，更新版本不再失效）"
                : $"防火墙入站规则更新失败（netsh 退出码 {exitCode}）：{output.Trim()}。" +
                  "局域网直连可能被拦截，远程监控将退回 Tunnel 中转。请以管理员身份运行一次本程序，" +
                  "或在「设置 → 远程监控」中点击「放行防火墙」。");
        }
        catch (Exception ex)
        {
            log?.Invoke("更新防火墙规则失败（需要管理员权限）：" + ex.Message +
                        "。局域网直连可能不可用，可在大屏电脑上以管理员身份执行：" +
                        $"netsh advfirewall firewall add rule name=\"{RuleName}\" dir=in action=allow protocol=TCP localport={port} profile=any");
        }
    }

    /// <summary>
    /// 版本更新后首次启动的防火墙自愈：检测端口规则，缺失时自动弹一次 UAC 静默补上。
    /// 端口规则与程序路径无关，补上后以后更新版本不再弹任何窗。
    /// 返回是否确认已有可用规则（或本次成功放行）。
    /// </summary>
    public static bool EnsureInboundRuleOnUpdate(int port, Action<string>? log = null)
    {
        if (!OperatingSystem.IsWindows()) return true;

        // 端口规则已存在 → 无需任何操作（放行一次后绝大多数启动都走这里）
        if (HasPortRule()) return true;

        // 本版本已询问过（用户拒绝或已自行处理）→ 不再重复弹 UAC
        if (WasPromptedForCurrentVersion())
        {
            log?.Invoke("本次更新尚未放行防火墙（此前已询问过），局域网直连可能被拦截；" +
                        "可在「设置 → 远程监控 → 放行防火墙」中手动处理。");
            return false;
        }
        MarkPromptedForCurrentVersion();

        var ok = EnsureInboundRuleElevated(port, out var message);
        log?.Invoke(ok ? $"检测到端口规则缺失，已自动放行防火墙（端口 {port}）。{message}"
                       : $"自动放行防火墙未完成：{message}");
        return ok;
    }

    private static bool HasPortRule()
    {
        // netsh show 无需管理员；端口规则存在时输出含 LocalPort 与允许动作
        var (_, output) = Run("netsh", "advfirewall firewall show rule name=\"" + RuleName + "\"");
        return output.Contains("LocalPort", StringComparison.OrdinalIgnoreCase) &&
               output.Contains("允许", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsElevated()
    {
        try
        {
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            return new System.Security.Principal.WindowsPrincipal(identity)
                .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    // 标记文件：记录「本次版本已询问过防火墙放行」，避免每次启动都弹 UAC
    private static string PromptMarkerPath => Path.Combine(
        Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory,
        "..", "..", "data", "Cache", "firewall-prompted.txt");

    private static bool WasPromptedForCurrentVersion()
    {
        try
        {
            var marker = PromptMarkerPath;
            return File.Exists(marker) &&
                   File.ReadAllText(marker).Trim() == CurrentVersionTag();
        }
        catch
        {
            return false;
        }
    }

    private static void MarkPromptedForCurrentVersion()
    {
        try
        {
            var marker = PromptMarkerPath;
            var dir = Path.GetDirectoryName(marker);
            if (dir != null) Directory.CreateDirectory(dir);
            File.WriteAllText(marker, CurrentVersionTag());
        }
        catch
        {
            // 标记失败只会导致下次多问一次，不影响功能
        }
    }

    private static string CurrentVersionTag()
    {
        try
        {
            return typeof(FirewallHelper).Assembly.GetName().Version?.ToString() ?? "unknown";
        }
        catch
        {
            return "unknown";
        }
    }

    /// <summary>
    /// 以管理员权限重建「按端口」的入站规则（触发一次 UAC 提示）。
    /// 供设置页「放行防火墙」按钮与版本更新自愈调用。端口规则不绑定程序路径，
    /// 应用更新、监听程序变化都不影响规则有效性。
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

    /// <summary>执行外部命令，返回 (退出码, 合并输出)。</summary>
    private static (int ExitCode, string Output) Run(string fileName, string arguments)
    {
        var psi = new ProcessStartInfo(fileName, arguments)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var proc = Process.Start(psi);
        if (proc == null) return (-1, "无法启动 " + fileName);
        // 必须读干输出，否则进程可能卡在缓冲区满
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(15000);
        return (proc.ExitCode, (stdout + " " + stderr).Trim());
    }
}
