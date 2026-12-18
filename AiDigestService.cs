using System;
using System.Collections.Generic;
using System.Linq;

namespace CopilotPulse;

public sealed record DigestBadge(string Icon, string TitleZh, string TitleEn, string DetailZh, string DetailEn);
public sealed record DigestEquivalent(string Key, string LabelZh, string LabelEn, decimal UnitUsd);

public sealed record AiDigestReport(
    string Month,
    decimal TotalSpend,
    decimal DailyAverage,
    int ActiveDays,
    DateTime? PeakDay,
    decimal? PeakDayDelta,
    decimal[] HourlySpend,
    int? PeakHour,
    string ChronotypeZh,
    string ChronotypeEn,
    int CompletedTasks,
    string? TopTaskName,
    decimal? TopTaskDelta,
    double CoffeeCups,
    ModelSpendSummary? ModelSummary,
    int MaxStreakDays = 0,
    IReadOnlyList<DigestBadge>? Badges = null);

public static class AiDigestService
{
    public static readonly DigestEquivalent[] Equivalents =
    {
        new("latte", "杯精品手冲", "artisanal lattes", 5m),
        new("luckin", "杯瑞幸拿铁", "Luckin coffees", 3.5m),
        new("kfc", "顿疯狂星期四", "KFC meals", 7m),
        new("hotpot", "顿火锅", "hotpot dinners", 25m),
        new("keyboard", "把客制化键盘", "custom keyboards", 150m)
    };

    public static DigestEquivalent ResolveEquivalent(string? key) =>
        Equivalents.FirstOrDefault(e => e.Key == key) ?? Equivalents[0];

    public static double ComputeEquivalentCount(decimal spend, string? key)
    {
        var eq = ResolveEquivalent(key);
        return Math.Round((double)(spend / eq.UnitUsd), 1);
    }

    public static AiDigestReport Build(
        string month,
        IReadOnlyList<HistoryFrame> frames,
        Consumption? current,
        IReadOnlyList<MeasurementTask> tasks,
        TimeZoneInfo zone,
        decimal? budget = null,
        DateTimeOffset? nowUtc = null)
    {
        var archive = ActivitySummary.Month(month, frames, tasks, zone);
        decimal totalSpend = current?.Ok == true && HistoryRanges.Period(current.FetchedAt) == month
            ? current.Total
            : archive.LastObserved ?? 0m;

        int activeDays = archive.Days.Count(d => d.Delta.HasValue && d.Delta.Value > 0);
        int divisorDays = Math.Max(1, activeDays > 0 ? activeDays : archive.Days.Count(d => d.Samples > 0));
        decimal dailyAverage = decimal.Round(totalSpend / divisorDays, 2);

        var peakDayUsage = archive.Days
            .Where(d => d.Delta.HasValue && d.Delta.Value > 0)
            .OrderByDescending(d => d.Delta!.Value)
            .FirstOrDefault();

        var monthStart = DateTimeOffset.ParseExact(month + "-01 +00:00", "yyyy-MM-dd zzz", System.Globalization.CultureInfo.InvariantCulture);
        var monthEnd = monthStart.AddMonths(1);
        var ordered = frames
            .Where(f => f.Time >= monthStart && f.Time < monthEnd)
            .OrderBy(f => f.Time)
            .ToArray();

        var hourlySpend = new decimal[24];
        for (int i = 1; i < ordered.Length; i++)
        {
            var a = ordered[i - 1];
            var b = ordered[i];
            double seconds = (b.Time - a.Time).TotalSeconds;
            if (a.Period != b.Period || seconds <= 0 || seconds > Math.Max(180, a.Cadence * 3.0 + 30)) continue;
            var delta = HistoryMath.BaselineNetChange(new[] { a, b }, null);
            if (!delta.HasValue || delta.Value <= 0) continue;
            int localHour = TimeZoneInfo.ConvertTime(b.Time, zone).Hour;
            hourlySpend[localHour] += delta.Value;
        }

        int? peakHour = null;
        decimal maxHourSpend = 0m;
        for (int h = 0; h < 24; h++)
        {
            if (hourlySpend[h] > maxHourSpend)
            {
                maxHourSpend = hourlySpend[h];
                peakHour = h;
            }
        }

        var (chronotypeZh, chronotypeEn) = ClassifyChronotype(peakHour);

        var monthTasks = tasks
            .Where(t => t.EndUtc.HasValue && t.StartUtc < monthEnd && t.EndUtc >= monthStart)
            .ToArray();
        string? topTaskName = null;
        decimal? topTaskDelta = null;
        foreach (var t in monthTasks)
        {
            var taskFrames = SamplingHealth.SliceSorted(ordered, f => f.Time, t.StartUtc, t.EndUtc!.Value);
            var delta = HistoryMath.BaselineNetChange(taskFrames, null);
            if (delta.HasValue && (!topTaskDelta.HasValue || delta.Value > topTaskDelta.Value))
            {
                topTaskDelta = delta.Value;
                topTaskName = t.Name;
            }
        }

        var modelSummary = current != null && HistoryRanges.Period(current.FetchedAt) == month
            ? ModelSpendAnalytics.Summarize(current, frames)
            : null;
        double coffeeCups = Math.Round((double)(totalSpend / 5m), 1);

        int maxStreak = 0, curStreak = 0;
        DateTime? prevDate = null;
        foreach (var d in archive.Days.Where(d => d.Delta.HasValue && d.Delta.Value > 0).OrderBy(d => d.Date))
        {
            if (prevDate.HasValue && (d.Date - prevDate.Value).Days == 1) curStreak++;
            else curStreak = 1;
            if (curStreak > maxStreak) maxStreak = curStreak;
            prevDate = d.Date;
        }

        var badges = new List<DigestBadge>();
        decimal nightSpend = 0m;
        for (int h = 0; h < 6; h++) nightSpend += hourlySpend[h];
        if (nightSpend > 0m)
            badges.Add(new("🦉", "深夜炼丹师", "Night Alchemist", "凌晨 00:00–05:59 有 AI 编码消耗", "Active AI coding during 00:00–05:59"));
        if (maxStreak >= 7)
            badges.Add(new("🔥", $"连击 {maxStreak} 天", $"{maxStreak}d Streak", $"连续 {maxStreak} 天保持 Copilot 活跃", $"Active for {maxStreak} consecutive days"));
        if (modelSummary?.Items.Count >= 4)
            badges.Add(new("🧪", "模型博学家", "Model Polyglot", $"本月使用 {modelSummary.Items.Count} 种不同模型", $"Used {modelSummary.Items.Count} distinct models this month"));
        var clockNow = nowUtc ?? DateTimeOffset.UtcNow;
        if (budget is > 0m && clockNow >= monthStart && clockNow < monthEnd)
        {
            double elapsed = (clockNow - monthStart).TotalSeconds / (monthEnd - monthStart).TotalSeconds;
            if (elapsed >= 0.5 && totalSpend / budget.Value < 0.40m)
                badges.Add(new("🧘", "预算控场王", "Budget Zen", "月度过半，预算消耗仍低于 40%", "Past mid-month with < 40% budget used"));
        }
        if (peakDayUsage?.Delta >= 50m)
            badges.Add(new("⚡", "单日高能", "Power Day", $"单日峰值突破 {peakDayUsage.Delta.Value:C0}", $"Single-day peak exceeded {peakDayUsage.Delta.Value:C0}"));

        return new AiDigestReport(
            month,
            totalSpend,
            dailyAverage,
            activeDays,
            peakDayUsage?.Date,
            peakDayUsage?.Delta,
            hourlySpend,
            peakHour,
            chronotypeZh,
            chronotypeEn,
            monthTasks.Length,
            topTaskName,
            topTaskDelta,
            coffeeCups,
            modelSummary,
            maxStreak,
            badges);
    }

    public static (string Zh, string En) ClassifyChronotype(int? peakHour) => peakHour switch
    {
        null => ("蓄势观察者", "Steady observer"),
        >= 0 and < 6 => ("深夜极客", "Night owl coder"),
        >= 6 and < 11 => ("清晨架构师", "Early-bird architect"),
        >= 11 and < 18 => ("日间主力", "Daytime builder"),
        _ => ("晚间冲刺手", "Evening sprinter")
    };
}
