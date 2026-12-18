using System;
using System.Collections.Generic;
using System.Globalization;

namespace CopilotPulse;

public sealed record ReminderNotification(string Key, string Title, string Body, bool IsWarning);

public sealed record ReminderEvaluationInput(
    Consumption? Data,
    string WarningMessage,
    DateTimeOffset NowUtc,
    DateTimeOffset SamplingWatchStartedUtc,
    bool Paused,
    TimeZoneInfo LocalZone,
    decimal? SpikeDelta = null,
    decimal? TodayDelta = null,
    int? TodayPeakHour = null,
    decimal? BudgetRemainingPercent = null);

public sealed record ReminderEvaluationResult(
    IReadOnlyList<ReminderNotification> Notifications,
    string StatusLabel,
    bool StateDirty);

public static class ReminderCoordinator
{
    public static ReminderEvaluationResult Evaluate(
        ReminderEvaluationInput input,
        ReminderState state,
        Preferences preferences,
        UsageWarnings usageWarnings)
    {
        DateTimeOffset now = input.NowUtc;
        var notifications = new List<ReminderNotification>();
        bool dirty = false;

        void Send(string key, string title, string body, bool once = false, bool warning = true)
        {
            if (ReminderPolicy.Due(state, key, preferences, now, once))
            {
                dirty = true;
                notifications.Add(new ReminderNotification(key, title, body, warning));
            }
        }

        bool active = input.Data != null && usageWarnings.Active(input.Data, preferences).Count > 0;
        string month = HistoryRanges.Period(now);
        string thresholdKey = $"threshold:{month}:{preferences.WarningMode}:{preferences.WarningPercent}:{preferences.WarningAmount}";
        bool fresh = input.Data?.Ok == true
            && HistoryRanges.Period(input.Data.FetchedAt) == month
            && now - input.Data.FetchedAt < TimeSpan.FromSeconds(Math.Max(180, preferences.RefreshSeconds * 3 + 30));

        if (fresh && active)
        {
            Send(thresholdKey, UiText.T("用量警告", "Usage warning"), input.WarningMessage);
        }

        if (fresh && preferences.SpikeAlertEnabled && input.SpikeDelta is decimal spikeDelta && spikeDelta >= preferences.SpikeAmount)
        {
            string spikeKey = $"spike:{month}:{preferences.SpikeWindowMinutes}:{preferences.SpikeAmount.ToString(CultureInfo.InvariantCulture)}";
            if (preferences.ReminderRepeatMinutes == 0)
                spikeKey += ":" + (now.ToUnixTimeSeconds() / Math.Max(60, preferences.SpikeWindowMinutes * 60));
            string spikeBody = preferences.HideAmounts
                ? UiText.T($"最近 {preferences.SpikeWindowMinutes} 分钟用量增量已达到设定突增阈值。", $"Usage increase over the last {preferences.SpikeWindowMinutes} minutes reached your spike threshold.")
                : UiText.T($"最近 {preferences.SpikeWindowMinutes} 分钟新增 +${spikeDelta:0.00}，已达到突增阈值 ${preferences.SpikeAmount:0.##}。", $"Usage increased +${spikeDelta:0.00} in the last {preferences.SpikeWindowMinutes} minutes (threshold ${preferences.SpikeAmount:0.##}).");
            Send(spikeKey, UiText.T("用量突增警告", "Usage spike alert"), spikeBody);
        }

        if (fresh && preferences.WarningEnabled && !active && state.ThresholdActive && state.ThresholdKey == thresholdKey && preferences.RecoveryReminder)
        {
            Send(
                "recovery:" + thresholdKey + ":" + state.Sent.GetValueOrDefault(thresholdKey).ToUnixTimeSeconds(),
                UiText.T("警告恢复", "Warning cleared"),
                UiText.T("最新读数已低于当前阈值。", "The latest reading is below the configured threshold."),
                once: true,
                warning: false);
        }

        if (fresh && (active || !ReminderPolicy.Muted(preferences, now)))
        {
            if (state.ThresholdActive != active) { state.ThresholdActive = active; dirty = true; }
            if (state.ThresholdKey != thresholdKey) { state.ThresholdKey = thresholdKey; dirty = true; }
        }

        var last = input.Data?.FetchedAt ?? input.SamplingWatchStartedUtc;
        if (last < input.SamplingWatchStartedUtc) last = input.SamplingWatchStartedUtc;
        bool interrupted = !input.Paused && now - last >= TimeSpan.FromMinutes(preferences.SamplingReminderMinutes);

        if (interrupted && preferences.SamplingReminder)
        {
            Send(
                "sampling:" + last.ToUnixTimeSeconds(),
                UiText.T("采样中断", "Sampling interrupted"),
                UiText.T("长时间未获得成功读数。请检查网络、登录或连接诊断。", "No successful reading recently. Check the network, sign-in or connection diagnostics."));
        }

        if (!interrupted && !input.Paused && state.SamplingInterrupted && fresh && preferences.SamplingReminder && preferences.RecoveryReminder)
        {
            Send(
                "sampling-recovered:" + now.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture),
                UiText.T("采样恢复", "Sampling resumed"),
                UiText.T("已重新获得成功读数。", "A successful reading has been received."),
                once: true,
                warning: false);
        }

        if (interrupted || !ReminderPolicy.Muted(preferences, now))
        {
            if (state.SamplingInterrupted != interrupted) { state.SamplingInterrupted = interrupted; dirty = true; }
        }

        var reset = HistoryRanges.Start("month", now).AddMonths(1);
        if (preferences.ResetReminder && reset - now <= TimeSpan.FromHours(preferences.ResetReminderHours))
        {
            var resetLocal = TimeZoneInfo.ConvertTime(reset, input.LocalZone);
            Send(
                "reset:" + reset.ToString("yyyyMM", CultureInfo.InvariantCulture),
                UiText.T("配额即将重置", "Quota resets soon"),
                UiText.T($"预计在本机时间 {resetLocal:MM/dd HH:mm} 重置（UTC 0点）。", $"Expected reset: {resetLocal:MM/dd HH:mm} local (00:00 UTC)."),
                once: true,
                warning: false);
        }

        if (preferences.DailyRecapEnabled && input.TodayDelta is decimal td && td > 0m)
        {
            var localNow = TimeZoneInfo.ConvertTime(now, input.LocalZone);
            if (localNow.Hour > preferences.DailyRecapHour || (localNow.Hour == preferences.DailyRecapHour && localNow.Minute >= preferences.DailyRecapMinute))
            {
                string spendStr = preferences.HideAmounts ? "••••" : $"${td:0.00}";
                string peakStr = input.TodayPeakHour is int ph ? UiText.T($" · 最忙时段 {ph:00}:00", $" · Peak {ph:00}:00") : "";
                string budgetStr = input.BudgetRemainingPercent is decimal br ? UiText.T($" · 本月预算剩余 {br:0.#}%", $" · {br:0.#}% budget left") : "";
                Send(
                    $"daily-recap:{localNow:yyyy-MM-dd}",
                    UiText.T("今日 Copilot 消耗微报", "Daily Copilot recap"),
                    UiText.T($"今日花费 {spendStr}{peakStr}{budgetStr}", $"Spent {spendStr} today{peakStr}{budgetStr}"),
                    once: true,
                    warning: false);
            }
        }

        string statusLabel = ReminderPolicy.Muted(preferences, now)
            ? UiText.T("通知静音", "Notifications muted")
            : active
                ? UiText.T("警告中", "Warning active")
                : UiText.T("通知正常", "Notifications ready");

        return new ReminderEvaluationResult(notifications, statusLabel, dirty);
    }
}
