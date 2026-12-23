using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CopilotPulse;

public static class SettingsPolicy
{
    public static readonly int[] RefreshOptions = { 15, 30, 60, 120, 300, 600 };
    public static readonly int[] FpsOptions = { 10, 15, 20, 30, 60 };
    public static readonly int[] SpikeWindowOptions = { 10, 15, 30, 60 };
    public static readonly int[] IslandHoverDelayOptions = { 500, 1000, 1500, 2000, 3000 };
    public static readonly string[] NumberFonts = { "skin", "Segoe UI", "Bahnschrift", "Consolas", "Cascadia Mono", "Georgia", "Impact" };
    public static string ResolveFont(string fallback, Preferences p) => p.NumberFont == "skin" ? fallback : p.NumberFont;
    public static decimal? QuotaPercent(Account a) => a.Limit > 0 ? a.Cost / a.Limit.Value * 100 : null;
    public static bool ShouldShowInTaskbar(string? displayMode, string? taskbarProgressMode, bool topmost)
    {
        if (!topmost) return true;
        return taskbarProgressMode switch
        {
            "always" => true,
            "off" => false,
            _ => displayMode is not ("mini" or "island")
        };
    }

    public static bool ShouldOpenIslandDrawerAbove(double windowTop, double collapsedHeight, double drawerHeight, double workAreaTop, double workAreaBottom, double gap = 6.0)
    {
        double spaceBelow = workAreaBottom - (windowTop + collapsedHeight);
        double spaceAbove = windowTop - workAreaTop;
        return spaceBelow < drawerHeight + gap && spaceAbove > spaceBelow;
    }
    public static bool IsValidWebhookUrl(string? url)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrWhiteSpace(uri.Host)) return true;
        return uri.Scheme == Uri.UriSchemeHttp
            && (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || uri.Host == "127.0.0.1"
                || uri.Host == "::1");
    }
    public static string? ResolveScheduledSkin(Preferences p, DateTimeOffset localNow)
    {
        if (!p.AutoSkinByTime) return null;
        int h = localNow.Hour;
        bool isDay = p.DayStartHour <= p.NightStartHour
            ? (h >= p.DayStartHour && h < p.NightStartHour)
            : (h >= p.DayStartHour || h < p.NightStartHour);
        return isDay ? p.DaySkinId : p.NightSkinId;
    }
    public static void Normalize(Preferences p)
    {
        if (!RefreshOptions.Contains(p.RefreshSeconds)) p.RefreshSeconds = 60;
        if (!FpsOptions.Contains(p.AnimationFps)) p.AnimationFps = 20;
        if (!NumberFonts.Contains(p.NumberFont)) p.NumberFont = "skin";
        if (p.UpdateRepository != "andylu_microsoft/copilot-pulse") p.UpdateRepository = "andylu1988/copilot-pulse";
        p.Language = p.Language == "en" ? "en" : "zh-CN";
        p.WarningMode = p.WarningMode == "amount" ? "amount" : "percent";
        p.WarningPercent = Math.Clamp(p.WarningPercent, 1, 100);
        p.WarningAmount = Math.Clamp(p.WarningAmount, .01m, 1_000_000_000m);
        if (!SpikeWindowOptions.Contains(p.SpikeWindowMinutes)) p.SpikeWindowMinutes = 15;
        p.SpikeAmount = Math.Clamp(p.SpikeAmount, 0.01m, 100_000m);
        p.WebhookUrl = (p.WebhookUrl ?? "").Trim();
        if (p.ReminderRepeatMinutes is not (0 or 60 or 240 or 1440)) p.ReminderRepeatMinutes = 60;
        p.QuietStartHour = Math.Clamp(p.QuietStartHour, 0, 23);
        p.QuietEndHour = Math.Clamp(p.QuietEndHour, 0, 23);
        p.ResetReminderHours = Math.Clamp(p.ResetReminderHours, 1, 168);
        p.SamplingReminderMinutes = Math.Clamp(p.SamplingReminderMinutes, 2, 120);
        p.MiniReturnMode = p.MiniReturnMode is "compact" or "full" ? p.MiniReturnMode : p.Compact ? "compact" : "full";
        p.MiniHistoryRange = string.IsNullOrWhiteSpace(p.MiniHistoryRange) ? "" : HistoryRanges.Normalize(p.MiniHistoryRange);
        if (p.MiniShowRecordDelta) p.MiniHistoryRange = "";
        if (p.MiniSecondaryMetric is not ("auto" or "total" or "task" or "today" or "24h" or "7d" or "month" or "rate" or "model")) p.MiniSecondaryMetric = "auto";
        if (p.IslandPrimaryMetric is not ("total" or "today" or "7d" or "task")) p.IslandPrimaryMetric = "total";
        if (p.IslandSlot2 is not ("none" or "model" or "today" or "7d" or "budget" or "rate" or "task")) p.IslandSlot2 = "today";
        if (p.IslandSlot3 is not ("none" or "auto" or "rate" or "today" or "budget" or "model" or "task")) p.IslandSlot3 = "model";
        if (!IslandHoverDelayOptions.Contains(p.IslandHoverDelayMs)) p.IslandHoverDelayMs = 2000;
        p.DayStartHour = Math.Clamp(p.DayStartHour, 0, 23);
        p.NightStartHour = Math.Clamp(p.NightStartHour, 0, 23);
        p.DailyRecapHour = Math.Clamp(p.DailyRecapHour, 0, 23);
        p.DailyRecapMinute = Math.Clamp(p.DailyRecapMinute, 0, 59);
        if (p.DigestEquivalentUnit is not ("latte" or "luckin" or "kfc" or "hotpot" or "keyboard")) p.DigestEquivalentUnit = "latte";
        p.DaySkinId = string.IsNullOrWhiteSpace(p.DaySkinId) ? "eink" : p.DaySkinId.Trim();
        p.NightSkinId = string.IsNullOrWhiteSpace(p.NightSkinId) ? "matrix" : p.NightSkinId.Trim();
        if (string.IsNullOrWhiteSpace(p.TaskbarProgressMode)) p.TaskbarProgressMode = p.ShowInTaskbarWithProgress ? "auto" : "off";
        else if (p.TaskbarProgressMode is not ("auto" or "always" or "off")) p.TaskbarProgressMode = "auto";
        p.ShowInTaskbarWithProgress = p.TaskbarProgressMode != "off";
        if (!string.IsNullOrWhiteSpace(p.MeasurementBaselineUtc))
        {
            if (DateTimeOffset.TryParse(p.MeasurementBaselineUtc, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal, out var baseline)) p.MeasurementBaselineUtc = baseline.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
            else p.MeasurementBaselineUtc = "";
        }
    }
}

public sealed record UsageProgressDisplay(string FullText, string MiniText);

public static class UsageProgressPolicy
{
    public static UsageProgressDisplay Format(Consumption? data, Preferences preferences, DateTimeOffset nowUtc, Func<decimal, string> formatMoney)
    {
        if (data == null) return new("", "");
        string text;
        string mini;
        if (preferences.WarningEnabled && preferences.WarningMode == "amount")
        {
            decimal percent = data.Total / preferences.WarningAmount * 100;
            text = UiText.T($"已达金额阈值的 {percent:0.00}% · 阈值 {formatMoney(preferences.WarningAmount)}", $"{percent:0.00}% of amount threshold · {formatMoney(preferences.WarningAmount)}");
            mini = UiText.T($"阈值进度 {percent:0.00}%", $"Threshold {percent:0.00}%");
        }
        else
        {
            var available = data.Accounts.Select(SettingsPolicy.QuotaPercent).Where(p => p.HasValue).Select(p => p!.Value).ToArray();
            if (available.Length > 0)
            {
                decimal max = available.Max();
                text = UiText.T($"最高账户配额使用 {max:0.00}%", $"Highest account quota used {max:0.00}%");
                if (preferences.WarningEnabled) text += UiText.T($" · 警告线 {preferences.WarningPercent:0.##}%", $" · Warn at {preferences.WarningPercent:0.##}%");
                mini = UiText.T($"最高配额 {max:0.00}%", $"Max quota {max:0.00}%");
            }
            else if (preferences.WarningEnabled)
            {
                text = UiText.T("页面未提供具体配额，百分比警告不可用（可改用金额阈值）", "No numeric quota; percentage warning unavailable (use amount threshold)");
                mini = UiText.T("配额百分比 —", "Quota —");
            }
            else
            {
                text = "";
                mini = "";
            }
        }
        if (data.FetchedAt.UtcDateTime.Month != nowUtc.Month || data.FetchedAt.UtcDateTime.Year != nowUtc.Year)
        {
            string cached = UiText.T("上月缓存", "Previous month cached");
            text = text.Length == 0 ? cached : text + " · " + cached;
        }
        return new(text, mini);
    }
}

public static class SystemClock
{
    public static DateTimeOffset Local(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, TimeZoneInfo.Local);
    public static bool TryParseLocalMinute(string dateText, string timeText, out DateTimeOffset utc)
    {
        utc = default;
        if (!DateTime.TryParseExact(dateText.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var date)) return false;
        if (!TimeSpan.TryParseExact(timeText.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out var clock)) return false;
        var local = new DateTime(date.Year, date.Month, date.Day, clock.Hours, clock.Minutes, 0, DateTimeKind.Unspecified);
        if (TimeZoneInfo.Local.IsInvalidTime(local) || TimeZoneInfo.Local.IsAmbiguousTime(local)) return false;
        try { utc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, TimeZoneInfo.Local)); return true; } catch (ArgumentException) { return false; }
    }
    public static string LocalMinute(DateTimeOffset utc) => TimeZoneInfo.ConvertTime(utc, TimeZoneInfo.Local).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    public static string ZoneLabel(DateTimeOffset time)
    {
        var zone = TimeZoneInfo.Local;
        var offset = zone.GetUtcOffset(time);
        return $"{zone.StandardName} · UTC{(offset < TimeSpan.Zero ? "−" : "+")}{offset.Duration():hh\\:mm}";
    }
}

public sealed class UsageWarnings
{
    private readonly HashSet<string> notified = new();
    public IReadOnlyList<string> Active(Consumption value, Preferences p)
    {
        if (!p.WarningEnabled || !value.Ok || HistoryRanges.Period(value.FetchedAt) != HistoryRanges.Period(DateTimeOffset.Now)) return Array.Empty<string>();
        if (p.WarningMode == "amount") return value.Total >= p.WarningAmount ? new[] { "total" } : Array.Empty<string>();
        return value.Accounts.Where(a => a.Limit > 0 && a.Cost / a.Limit.Value * 100 >= p.WarningPercent)
            .Select(a => a.Name + "\n" + a.Login).Distinct().ToArray();
    }
    public bool ShouldNotify(Consumption value, Preferences p)
    {
        var active = Active(value, p);
        string prefix = HistoryRanges.Period(value.FetchedAt) + "|" + p.WarningMode + "|" +
            (p.WarningMode == "amount" ? p.WarningAmount : p.WarningPercent).ToString(CultureInfo.InvariantCulture) + "|";
        // Remember suppression across refreshes within this process; a UTC quota month or changed threshold starts a new key.
        bool fresh = false;
        foreach (string key in active) fresh |= notified.Add(prefix + key);
        return fresh;
    }
}
