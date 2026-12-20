using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using ClassPixelPro.Core;
using ClassPixelPro.Core.Abstractions.Services;
using ClassPixelPro.Core.Abstractions.Services.Management;
using ClassPixelPro.Shared;
using ClassPixelPro.Shared.Models.Profile;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ClassPixelPro.Services.Management;

/// <summary>
/// 考试模式服务：每 60 秒从集控拉取对本机生效的考试计划，按本地时间评估是否处于考试窗口。
/// 生效期间按计划要求隐藏课表/倒计时、静音自动提醒（远程喊话不禁用）。
/// 考试计划条目由后台按组织统一作息解析成具体起止时刻，这里无需再查作息表。
/// </summary>
public class ExamModeService : Microsoft.Extensions.Hosting.BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(60);

    public static ExamModeService? Instance { get; private set; }

    private readonly ILogger<ExamModeService> _logger;
    private readonly List<JsonElement> _plans = [];

    private List<JsonElement> Plans
    {
        get
        {
            lock (this) { return _plans; }
        }
    }

    /// <summary>当前是否处于考试窗口。</summary>
    public bool IsActive { get; private set; }

    /// <summary>当前生效的考试名称（多个时取第一个）。</summary>
    public string ExamName { get; private set; } = "";

    /// <summary>是否要求隐藏课表与倒计时。</summary>
    public bool HideSchedule { get; private set; }

    /// <summary>是否要求静音自动提醒。</summary>
    public bool MuteReminders { get; private set; }

    /// <summary>考试状态变化（进入/退出考试窗口）时触发。</summary>
    public event Action? StateChanged;

    public ExamModeService(ILogger<ExamModeService> logger)
    {
        _logger = logger;
        Instance = this;
    }

    /// <summary>自动提醒（上下课/放学/天气）是否应被静音。供各提醒提供方快速判断。</summary>
    public static bool IsMuteActive => Instance is { IsActive: true, MuteReminders: true };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("考试模式服务已启动");
        using var timer = new PeriodicTimer(TickInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RefreshPlansAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "拉取考试计划失败，沿用上次结果");
            }

            try
            {
                Evaluate();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "评估考试窗口失败");
            }

            try { await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task RefreshPlansAsync(CancellationToken ct)
    {
        var mgmt = IAppHost.TryGetService<IManagementService>();
        if (mgmt is not { IsManagementEnabled: true }) return;
        var baseUrl = mgmt.GetManagementBaseUrl();
        if (string.IsNullOrEmpty(baseUrl)) return;
        var orgId = mgmt.GetOrganizationId();
        if (string.IsNullOrEmpty(orgId)) return;
        var cuid = mgmt.Persist.ClientUniqueId.ToString();
        var url = $"{baseUrl}/api/mgmt/{orgId}/serverless/exam-schedules?cuid={cuid}";

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        var text = await http.GetStringAsync(url, ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(text);
        var plans = new List<JsonElement>();
        if (doc.RootElement.TryGetProperty("plans", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var p in arr.EnumerateArray())
            {
                plans.Add(p.Clone());
            }
        }
        lock (this) { _plans.Clear(); _plans.AddRange(plans); }
    }

    private void Evaluate()
    {
        var now = DateTime.Now;
        bool isActive = false;
        var name = "";
        var hide = false;
        var mute = false;
        foreach (var plan in Plans)
        {
            if (!IsPlanActiveNow(plan, now)) continue;
            isActive = true;
            hide |= plan.TryGetProperty("hideSchedule", out var hs) && hs.ValueKind == JsonValueKind.True;
            mute |= plan.TryGetProperty("muteReminders", out var mr) && mr.ValueKind == JsonValueKind.True;
            if (name.Length == 0 && plan.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
            {
                name = n.GetString() ?? "";
            }
        }

        // 每轮都应用（幂等）：跨天考试需要在次日刷新临时课表 SetupTime，
        // 否则会被「过期临时课表清理」在次日恢复原课表。
        Dispatcher.UIThread.Post(() =>
        {
            try { ApplyExamTempSchedule(isActive); }
            catch (Exception ex) { _logger.LogError(ex, "应用考试临时课表失败"); }
        });

        if (isActive == IsActive && name == ExamName && hide == HideSchedule && mute == MuteReminders)
        {
            return;
        }

        IsActive = isActive;
        ExamName = name;
        HideSchedule = hide;
        MuteReminders = mute;
        _logger.LogInformation("考试模式状态变更：{State}（{Name}，隐藏课表={Hide}，静音提醒={Mute}）",
            isActive ? "进入考试窗口" : "考试结束", name, hide, mute);
        Dispatcher.UIThread.Post(() => StateChanged?.Invoke());
    }

    // ===== 考试日临时课表 =====
    private const string ExamEmptyPlanName = "考试模式·无课程";
    private Guid? _preExamTempClassPlanId;
    private bool _examTempApplied;

    /// <summary>
    /// 进入考试窗口：把当天课表切到「考试模式·无课程」空课表（当天无课可上），
    /// 退出时恢复考试前的状态。未启用临时课表时恢复为无临时课表（回正常课表）。
    /// 幂等：active 期间每天重设 SetupTime，避免跨天被「过期临时课表清理」恢复原课表。
    /// </summary>
    private void ApplyExamTempSchedule(bool active)
    {
        // 按接口解析：容器只注册了 IProfileService → ProfileService（无具体类自映射），
        // 按具体类解析永远返回 null，考试空课表从未被应用（此前还静默无日志）。
        var profileService = IAppHost.TryGetService<IProfileService>();
        if (profileService?.Profile == null) return;
        var profile = profileService.Profile;

        if (active)
        {
            var emptyId = EnsureExamEmptyPlan(profile);
            // 幂等：已应用且仍指向考试空课表时，仅刷新 SetupTime（跨天考试每天续期）
            if (_examTempApplied && profile.TempClassPlanId == emptyId)
            {
                if (profile.TempClassPlanSetupTime.Date != DateTime.Now.Date)
                    profile.TempClassPlanSetupTime = DateTime.Now;
                return;
            }
            if (!_examTempApplied)
            {
                // 首次进入：记录考试前的临时课表状态，退出时还原
                _preExamTempClassPlanId = profile.TempClassPlanId;
                _examTempApplied = true;
            }
            profile.TempClassPlanId = emptyId;
            profile.TempClassPlanSetupTime = DateTime.Now;
            _logger.LogInformation("考试模式：当天课表已切换为「{Name}」（无课程）", ExamEmptyPlanName);
        }
        else if (_examTempApplied)
        {
            // 退出：还原考试前的临时课表（null = 清除临时课表，回正常课表）
            profile.TempClassPlanId = _preExamTempClassPlanId;
            _preExamTempClassPlanId = null;
            _examTempApplied = false;
            _logger.LogInformation("考试结束：已恢复原课表");
        }
    }

    /// <summary>查找或创建「考试模式·无课程」空课表（无任何课程条目，仅用于考试日占位）。</summary>
    private static Guid EnsureExamEmptyPlan(Profile profile)
    {
        foreach (var kv in profile.ClassPlans)
        {
            if (kv.Value.Name == ExamEmptyPlanName) return kv.Key;
        }
        var id = Guid.NewGuid();
        profile.ClassPlans[id] = new ClassPlan { Name = ExamEmptyPlanName };
        return id;
    }

    private static bool IsPlanActiveNow(JsonElement plan, DateTime now)
    {
        if (!plan.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array)
        {
            return false;
        }
        foreach (var entry in entries.EnumerateArray())
        {
            if (IsEntryActive(entry, now)) return true;
        }
        return false;
    }

    private static bool IsEntryActive(JsonElement entry, DateTime now)
    {
        var today = now.ToString("yyyy-MM-dd");
        var dateStart = entry.TryGetProperty("dateStart", out var ds) && ds.ValueKind == JsonValueKind.String
            ? ds.GetString() : null;
        if (string.IsNullOrEmpty(dateStart)) return false;
        var dateEnd = entry.TryGetProperty("dateEnd", out var de) && de.ValueKind == JsonValueKind.String
            ? de.GetString() : dateStart;
        if (today.CompareTo(dateStart) < 0 || today.CompareTo(dateEnd) > 0) return false;

        var timeMode = entry.TryGetProperty("timeMode", out var tm) && tm.ValueKind == JsonValueKind.String
            ? tm.GetString() : "range";
        if (timeMode == "all_day") return true;

        var minutes = now.Hour * 60 + now.Minute;
        var start = ParseMinutes(entry, "startTime");
        var end = ParseMinutes(entry, "endTime");
        return start is int s && end is int e2 && minutes >= s && minutes < e2;
    }

    private static int? ParseMinutes(JsonElement entry, string prop)
    {
        if (!entry.TryGetProperty(prop, out var v) || v.ValueKind != JsonValueKind.String) return null;
        var t = v.GetString();
        if (string.IsNullOrEmpty(t) || t.Length < 4) return null;
        var parts = t.Split(':');
        if (!int.TryParse(parts[0], out var h) || !int.TryParse(parts[1], out var m)) return null;
        return h * 60 + m;
    }

}

