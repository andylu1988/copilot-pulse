using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace CopilotPulse;

public sealed record ModelSpendItem(
    string Name,
    decimal Cost,
    double SharePercent,
    string ColorHex,
    decimal? DeltaFromPrevious);

public sealed record ModelShareShift(string Name, double DeltaSharePercent, string ColorHex);

public sealed record ModelSpendSummary(
    IReadOnlyList<ModelSpendItem> Items,
    decimal AttributedTotal,
    decimal LiveTotal,
    decimal UnattributedDelta,
    double? CoveragePercent,
    bool PartialCoverage,
    bool PriorDay,
    string DataRetrievedLabel,
    ModelSpendItem? TopModel);

public static class ModelSpendAnalytics
{
    public const string MyAiSpendUrl = "https://aka.ms/MyAISpend";

    private static readonly string[] FallbackPalette =
    {
        "#78B6FF", "#68DAC8", "#F4A261", "#C68DF5", "#E9C46A", "#F08CAE"
    };

    public static string ColorFor(string modelName, int fallbackIndex = 0)
    {
        string lower = (modelName ?? "").Trim().ToLowerInvariant();
        if (lower.Contains("gemini")) return "#E06C75";
        if (lower.Contains("mai")) return "#56C999";
        if (lower.Contains("avocet")) return "#E5B567";
        if (lower.Contains("sol")) return "#5BA8FF";
        if (lower.Contains("claude")) return "#C68DF5";
        if (lower.Contains("gpt") || lower.Contains("openai") || lower == "o1" || lower == "o3" || lower == "o4") return "#4FD1C5";
        if (lower == "other") return "#8B9BB4";
        int index = Math.Abs(fallbackIndex) % FallbackPalette.Length;
        return FallbackPalette[index];
    }

    public static string Signature(IReadOnlyList<ModelSpend>? models)
    {
        if (models == null || models.Count == 0) return "";
        var sb = new StringBuilder();
        foreach (var m in models.Where(m => m != null && !string.IsNullOrWhiteSpace(m.Name) && m.Cost >= 0)
                     .OrderBy(m => m.Name.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            if (sb.Length > 0) sb.Append(';');
            sb.Append(m.Name.Trim().ToLowerInvariant()).Append('=').Append(m.Cost.ToString("0.00", CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    public static string Signature(IReadOnlyList<HistoryModel>? models)
    {
        if (models == null || models.Count == 0) return "";
        var sb = new StringBuilder();
        foreach (var m in models.Where(m => m != null && !string.IsNullOrWhiteSpace(m.Name) && m.Cost >= 0)
                     .OrderBy(m => m.Name.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            if (sb.Length > 0) sb.Append(';');
            sb.Append(m.Name.Trim().ToLowerInvariant()).Append('=').Append(m.Cost.ToString("0.00", CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    public static ModelSpendSummary? Summarize(Consumption? data, IReadOnlyList<HistoryFrame>? history = null)
    {
        if (data?.Models == null || data.Models.Count == 0) return null;
        var valid = data.Models
            .Where(m => m != null && !string.IsNullOrWhiteSpace(m.Name) && m.Cost >= 0)
            .Select(m => new { Name = m.Name.Trim(), m.Cost })
            .OrderByDescending(m => m.Cost)
            .ThenBy(m => string.Equals(m.Name, "Other", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (valid.Length == 0) return null;

        decimal attributed = valid.Sum(m => m.Cost);
        Dictionary<string, decimal>? previousCosts = null;
        if (history != null && history.Count > 0)
        {
            string currentSig = Signature(data.Models);
            string currentPeriod = HistoryRanges.Period(data.FetchedAt == default ? DateTimeOffset.UtcNow : data.FetchedAt);
            var previousFrame = history
                .Where(f => f != null && f.Period == currentPeriod && f.Models is { Count: > 0 } && Signature(f.Models) != currentSig)
                .OrderByDescending(f => f.Time)
                .FirstOrDefault();
            if (previousFrame?.Models != null)
            {
                previousCosts = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
                foreach (var pm in previousFrame.Models)
                {
                    if (pm != null && !string.IsNullOrWhiteSpace(pm.Name))
                        previousCosts[pm.Name.Trim()] = pm.Cost;
                }
            }
        }

        var items = new List<ModelSpendItem>(valid.Length);
        for (int i = 0; i < valid.Length; i++)
        {
            var entry = valid[i];
            double share = attributed > 0 ? (double)(entry.Cost / attributed * 100m) : 0;
            decimal? delta = previousCosts == null
                ? null
                : previousCosts.TryGetValue(entry.Name, out var prev)
                    ? entry.Cost - prev
                    : entry.Cost;
            items.Add(new ModelSpendItem(entry.Name, entry.Cost, share, ColorFor(entry.Name, i), delta));
        }

        double? coverage = data.Total > 0 ? Math.Clamp((double)(attributed / data.Total * 100m), 0, 999.9) : null;
        return new ModelSpendSummary(
            items,
            attributed,
            data.Total,
            data.Total - attributed,
            coverage,
            data.ModelSpendPartialCoverage,
            data.ModelSpendPriorDay,
            data.DataRetrievedLabel ?? "",
            items[0]);
    }

    public static IReadOnlyList<ModelShareShift> ComputeShareShifts(Consumption? data, IReadOnlyList<HistoryFrame>? history, int windowDays = 7)
    {
        var current = Summarize(data, null);
        if (current == null || history == null || history.Count == 0) return Array.Empty<ModelShareShift>();
        var anchor = data!.FetchedAt == default ? DateTimeOffset.UtcNow : data.FetchedAt;
        string currentPeriod = HistoryRanges.Period(anchor);
        string currentSig = Signature(data.Models);
        var windowStart = anchor.AddDays(-Math.Max(1, windowDays));

        var baselineFrame = history
            .Where(f => f != null && f.Period == currentPeriod && f.Time >= windowStart && f.Models is { Count: > 0 } && Signature(f.Models) != currentSig)
            .OrderBy(f => f.Time)
            .FirstOrDefault();
        if (baselineFrame?.Models == null) return Array.Empty<ModelShareShift>();

        var prevValid = baselineFrame.Models
            .Where(m => m != null && !string.IsNullOrWhiteSpace(m.Name) && m.Cost >= 0)
            .ToArray();
        decimal prevTotal = prevValid.Sum(m => m.Cost);
        if (prevTotal <= 0m) return Array.Empty<ModelShareShift>();

        var prevShares = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var pm in prevValid)
            prevShares[pm.Name.Trim()] = (double)(pm.Cost / prevTotal * 100m);

        var shifts = new List<ModelShareShift>();
        foreach (var item in current.Items)
        {
            double prevShare = prevShares.TryGetValue(item.Name, out var ps) ? ps : 0.0;
            double delta = item.SharePercent - prevShare;
            if (Math.Abs(delta) >= 0.5)
                shifts.Add(new ModelShareShift(item.Name, Math.Round(delta, 1), item.ColorHex));
        }
        return shifts.OrderByDescending(s => Math.Abs(s.DeltaSharePercent)).Take(3).ToArray();
    }
}
