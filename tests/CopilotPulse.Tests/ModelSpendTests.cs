using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace CopilotPulse.Tests;

public sealed class ModelSpendTests
{
    [Fact]
    public void Summarize_ComputesSharesCoverageUnattributedAndSameMonthDelta()
    {
        var now = new DateTimeOffset(2026, 12, 18, 10, 56, 0, TimeSpan.Zero);
        var current = new Consumption
        {
            Ok = true,
            Total = 225.74m,
            FetchedAt = now,
            ModelSpendPartialCoverage = true,
            ModelSpendPriorDay = true,
            DataRetrievedLabel = "Dec 18, 2026, 10:56 AM",
            Accounts = new() { new Account { Name = "microsoft (EMU)", Login = "andylu_microsoft", Kind = "EMU account", Cost = 225.74m, Limit = 10000m, Percent = 2.26 } },
            Models = new()
            {
                new ModelSpend { Name = "Other", Cost = 0.49m },
                new ModelSpend { Name = "Gemini", Cost = 136.31m },
                new ModelSpend { Name = "MAI Code", Cost = 48.01m }
            }
        };

        var history = new List<HistoryFrame>
        {
            // Previous UTC month should be ignored for delta
            new()
            {
                Time = now.AddMonths(-1),
                Period = HistoryRanges.Period(now.AddMonths(-1)),
                Total = 500m,
                Accounts = new() { new HistoryAccount { Name = "microsoft (EMU)", Login = "andylu_microsoft", Cost = 500m } },
                Models = new() { new HistoryModel { Name = "Gemini", Cost = 400m } }
            },
            // Same UTC month prior snapshot
            new()
            {
                Time = now.AddDays(-1),
                Period = HistoryRanges.Period(now),
                Total = 190m,
                Accounts = new() { new HistoryAccount { Name = "microsoft (EMU)", Login = "andylu_microsoft", Cost = 190m } },
                Models = new()
                {
                    new HistoryModel { Name = "Gemini", Cost = 120.00m },
                    new HistoryModel { Name = "MAI Code", Cost = 48.01m }
                }
            }
        };

        var summary = ModelSpendAnalytics.Summarize(current, history);
        Assert.NotNull(summary);
        Assert.Equal(184.81m, summary!.AttributedTotal);
        Assert.Equal(225.74m, summary.LiveTotal);
        Assert.Equal(40.93m, summary.UnattributedDelta);
        Assert.NotNull(summary.CoveragePercent);
        Assert.InRange(summary.CoveragePercent!.Value, 81.8, 82.0);
        Assert.Equal("Gemini", summary.TopModel?.Name);
        Assert.Equal(16.31m, summary.Items[0].DeltaFromPrevious);
        Assert.Equal(0m, summary.Items[1].DeltaFromPrevious);
        Assert.Equal(0.49m, summary.Items[2].DeltaFromPrevious);
        Assert.Equal(ModelSpendAnalytics.ColorFor("Gemini"), summary.Items[0].ColorHex);
    }

    [Fact]
    public void HistoryRepository_DeduplicatesUnchangedModelSnapshotsAndReadsLegacyFrames()
    {
        using var dir = new TestWorkspace();
        string legacyLine = "{\"version\":1,\"time\":\"2026-12-01T01:00:00Z\",\"period\":\"2026-12\",\"total\":10.0,\"cadence\":60,\"accounts\":[{\"name\":\"a\",\"login\":\"u\",\"cost\":10.0}]}\n";
        File.WriteAllText(Path.Combine(dir.Root, "2026-12.jsonl"), legacyLine);

        var repo = new HistoryRepository(dir.Root);
        var t1 = new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
        var sample1 = new Consumption
        {
            Ok = true,
            Total = 100m,
            FetchedAt = t1,
            Accounts = new() { new Account { Name = "a", Login = "u", Cost = 100m } },
            Models = new() { new ModelSpend { Name = "Gemini", Cost = 80m } }
        };
        var sample2 = new Consumption
        {
            Ok = true,
            Total = 105m,
            FetchedAt = t1.AddMinutes(1),
            Accounts = new() { new Account { Name = "a", Login = "u", Cost = 105m } },
            Models = new() { new ModelSpend { Name = "Gemini", Cost = 80m } }
        };
        var sample3 = new Consumption
        {
            Ok = true,
            Total = 120m,
            FetchedAt = t1.AddDays(1),
            Accounts = new() { new Account { Name = "a", Login = "u", Cost = 120m } },
            Models = new() { new ModelSpend { Name = "Gemini", Cost = 95m } }
        };

        Assert.True(repo.Record(sample1, 60));
        Assert.True(repo.Record(sample2, 60));
        Assert.True(repo.Record(sample3, 60));

        var all = repo.ReadAll();
        Assert.Equal(4, all.Count);
        Assert.Null(all[0].Models);
        Assert.NotNull(all[1].Models);
        Assert.Null(all[2].Models);
        Assert.NotNull(all[3].Models);
        Assert.Equal(95m, all[3].Models![0].Cost);
    }

    [Fact]
    public void SettingsAndStatusSummary_SupportModelMetricAndPrivacyRedaction()
    {
        var prefs = new Preferences { MiniSecondaryMetric = "model", HideAmounts = false };
        SettingsPolicy.Normalize(prefs);
        Assert.Equal("model", prefs.MiniSecondaryMetric);

        var data = new Consumption
        {
            Ok = true,
            Total = 200m,
            FetchedAt = DateTimeOffset.UtcNow,
            Accounts = new() { new Account { Name = "a", Login = "u", Cost = 200m } },
            Models = new()
            {
                new ModelSpend { Name = "Gemini", Cost = 150m },
                new ModelSpend { Name = "MAI Code", Cost = 50m }
            }
        };

        var visible = IntegrationService.BuildStatusSummary(data, "live", prefs, 10m, 2m, null, null, false, DateTimeOffset.UtcNow);
        Assert.Equal("Gemini", visible.TopModelName);
        Assert.Equal(75.0, visible.TopModelSharePercent);
        Assert.Equal(2, visible.Models?.Count);

        prefs.HideAmounts = true;
        var hidden = IntegrationService.BuildStatusSummary(data, "live", prefs, 10m, 2m, null, null, false, DateTimeOffset.UtcNow);
        Assert.Equal("Gemini", hidden.TopModelName);
        Assert.Null(hidden.Models);
    }

    [Fact]
    public void ComputeShareShifts_DetectsSevenDayPreferenceChange()
    {
        var now = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
        var history = new[]
        {
            new HistoryFrame
            {
                Time = now.AddDays(-5),
                Period = "2026-12",
                Total = 100m,
                Models = new()
                {
                    new HistoryModel { Name = "Gemini", Cost = 50m },
                    new HistoryModel { Name = "Claude", Cost = 50m }
                }
            }
        };
        var current = new Consumption
        {
            Ok = true,
            Total = 200m,
            FetchedAt = now,
            Models = new()
            {
                new ModelSpend { Name = "Gemini", Cost = 150m },
                new ModelSpend { Name = "Claude", Cost = 50m }
            }
        };

        var shifts = ModelSpendAnalytics.ComputeShareShifts(current, history, 7);
        Assert.Equal(2, shifts.Count);
        Assert.Equal("Gemini", shifts[0].Name);
        Assert.Equal(25.0, shifts[0].DeltaSharePercent);
        Assert.Equal("Claude", shifts[1].Name);
        Assert.Equal(-25.0, shifts[1].DeltaSharePercent);
    }
}
