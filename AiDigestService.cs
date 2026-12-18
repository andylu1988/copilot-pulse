using System;
using System.Collections.Generic;
using System.Linq;

namespace CopilotPulse;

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
    ModelSpendSummary? ModelSummary);

public static class AiDigestService
{
    public static AiDigestReport Build(
        string month,
        IReadOnlyList<HistoryFrame> frames,
        Consumption? current,
        IReadOnlyList<MeasurementTask> tasks,
        TimeZoneInfo zone)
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
            modelSummary);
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
