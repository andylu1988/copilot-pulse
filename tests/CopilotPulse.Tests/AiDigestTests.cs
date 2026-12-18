using System;
using System.Collections.Generic;
using Xunit;

namespace CopilotPulse.Tests;

public sealed class AiDigestTests
{
    private static HistoryFrame Frame(DateTimeOffset time, decimal total) => HistoryFrame.From(new Consumption
    {
        Ok = true,
        FetchedAt = time,
        Total = total,
        Accounts = new() { new Account { Name = "Enterprise", Login = "user", Cost = total } }
    }, 60);

    [Fact]
    public void Build_ComputesHourlyRhythmPeakDayChronotypeAndCoffeeCups()
    {
        var zone = TimeZoneInfo.Utc;
        var baseTime = new DateTimeOffset(2026, 12, 10, 2, 0, 0, TimeSpan.Zero);
        var frames = new List<HistoryFrame>
        {
            Frame(baseTime, 10m),
            Frame(baseTime.AddMinutes(1), 35m), // +$25 at 02:01 UTC -> Night owl coder
            Frame(baseTime.AddHours(12), 35m),
            Frame(baseTime.AddHours(12).AddMinutes(1), 45m) // +$10 at 14:01 UTC
        };
        var current = new Consumption
        {
            Ok = true,
            FetchedAt = baseTime.AddHours(12).AddMinutes(1),
            Total = 50m,
            Accounts = new() { new Account { Name = "Enterprise", Login = "user", Cost = 50m } },
            Models = new() { new ModelSpend { Name = "Gemini", Cost = 40m } }
        };
        var tasks = new List<MeasurementTask>
        {
            new() { Id = "t1", Name = "Fix bug", StartUtc = baseTime, EndUtc = baseTime.AddMinutes(1), Cadence = 60 }
        };

        var digest = AiDigestService.Build("2026-12", frames, current, tasks, zone);
        Assert.Equal(50m, digest.TotalSpend);
        Assert.Equal(1, digest.ActiveDays);
        Assert.Equal(2, digest.PeakHour);
        Assert.Equal("深夜极客", digest.ChronotypeZh);
        Assert.Equal(1, digest.CompletedTasks);
        Assert.Equal("Fix bug", digest.TopTaskName);
        Assert.Equal(10.0, digest.CoffeeCups);
        Assert.Equal("Gemini", digest.ModelSummary?.TopModel?.Name);
    }

    [Fact]
    public void DisplayModes_SupportsIslandAndSpikeOncePerBucket()
    {
        Assert.Equal("island", DisplayModes.Normalize("island", false));
        Assert.Equal("灵动岛", DisplayModes.Label("island"));

        var now = new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
        var prefs = new Preferences { SpikeAlertEnabled = true, SpikeWindowMinutes = 15, SpikeAmount = 10m, ReminderRepeatMinutes = 0 };
        var state = new ReminderState();
        var warnings = new UsageWarnings();
        var data = new Consumption { Ok = true, Total = 50m, FetchedAt = now, Accounts = new() { new Account { Name = "a", Login = "u", Cost = 50m } } };

        var first = ReminderCoordinator.Evaluate(new ReminderEvaluationInput(data, "", now, now, false, TimeZoneInfo.Utc, 15m), state, prefs, warnings);
        Assert.Single(first.Notifications);

        var later = now.AddMinutes(20);
        var data2 = new Consumption { Ok = true, Total = 65m, FetchedAt = later, Accounts = new() { new Account { Name = "a", Login = "u", Cost = 65m } } };
        var second = ReminderCoordinator.Evaluate(new ReminderEvaluationInput(data2, "", later, now, false, TimeZoneInfo.Utc, 15m), state, prefs, warnings);
        Assert.Single(second.Notifications);
    }

    [Fact]
    public void SettingsPolicy_NormalizesDynamicIslandSlots()
    {
        var valid = new Preferences { IslandPrimaryMetric = "7d", IslandSlot2 = "budget", IslandSlot3 = "none" };
        SettingsPolicy.Normalize(valid);
        Assert.Equal("7d", valid.IslandPrimaryMetric);
        Assert.Equal("budget", valid.IslandSlot2);
        Assert.Equal("none", valid.IslandSlot3);

        var invalid = new Preferences { IslandPrimaryMetric = "bogus", IslandSlot2 = "bad", IslandSlot3 = "unknown" };
        SettingsPolicy.Normalize(invalid);
        Assert.Equal("total", invalid.IslandPrimaryMetric);
        Assert.Equal("today", invalid.IslandSlot2);
        Assert.Equal("model", invalid.IslandSlot3);
    }

    [Fact]
    public void SettingsPolicy_NormalizesAndMigratesTaskbarProgressMode()
    {
        var defaultPrefs = new Preferences();
        SettingsPolicy.Normalize(defaultPrefs);
        Assert.Equal("auto", defaultPrefs.TaskbarProgressMode);
        Assert.True(defaultPrefs.ShowInTaskbarWithProgress);

        var legacyOff = new Preferences { ShowInTaskbarWithProgress = false, TaskbarProgressMode = "" };
        SettingsPolicy.Normalize(legacyOff);
        Assert.Equal("off", legacyOff.TaskbarProgressMode);
        Assert.False(legacyOff.ShowInTaskbarWithProgress);

        var always = new Preferences { TaskbarProgressMode = "always" };
        SettingsPolicy.Normalize(always);
        Assert.Equal("always", always.TaskbarProgressMode);
        Assert.True(always.ShowInTaskbarWithProgress);

        var invalid = new Preferences { TaskbarProgressMode = "weird" };
        SettingsPolicy.Normalize(invalid);
        Assert.Equal("auto", invalid.TaskbarProgressMode);
    }

    [Fact]
    public void AiDigestService_ComputesBadgesAndFunEquivalents()
    {
        var zone = TimeZoneInfo.Utc;
        var frames = new[]
        {
            new HistoryFrame { Time = new DateTimeOffset(2026, 12, 18, 1, 0, 0, TimeSpan.Zero), Period = "2026-12", Cadence = 60, Total = 10m },
            new HistoryFrame { Time = new DateTimeOffset(2026, 12, 18, 1, 1, 0, TimeSpan.Zero), Period = "2026-12", Cadence = 60, Total = 70m }
        };
        var current = new Consumption
        {
            Ok = true,
            Total = 70m,
            FetchedAt = new DateTimeOffset(2026, 12, 18, 2, 0, 0, TimeSpan.Zero),
            Models = new()
            {
                new ModelSpend { Name = "Gemini", Cost = 30m },
                new ModelSpend { Name = "MAI Code", Cost = 20m },
                new ModelSpend { Name = "Avocet", Cost = 10m },
                new ModelSpend { Name = "Sol", Cost = 10m }
            }
        };
        var digest = AiDigestService.Build("2026-12", frames, current, Array.Empty<MeasurementTask>(), zone, budget: 500m, nowUtc: new DateTimeOffset(2026, 12, 18, 2, 0, 0, TimeSpan.Zero));
        Assert.NotNull(digest.Badges);
        Assert.Contains(digest.Badges!, b => b.Icon == "🦉");
        Assert.Contains(digest.Badges!, b => b.Icon == "🧪");
        Assert.Contains(digest.Badges!, b => b.Icon == "🧘");
        Assert.Contains(digest.Badges!, b => b.Icon == "⚡");
        Assert.Equal(20.0, AiDigestService.ComputeEquivalentCount(70m, "luckin"));
        Assert.Equal(10.0, AiDigestService.ComputeEquivalentCount(70m, "kfc"));
    }

    [Fact]
    public void PacingWithDefault_UsesThousandDollarFallbackWhenUnconfigured()
    {
        var now = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
        var data = new Consumption { Ok = true, Total = 250m, FetchedAt = now };

        var defaultPrefs = new Preferences { WarningEnabled = false };
        var fallback = QuotaForecasting.PacingWithDefault(data, defaultPrefs, now);
        Assert.NotNull(fallback);
        Assert.True(fallback!.IsDefaultBudget);
        Assert.Equal(1000m, fallback.Budget);
        Assert.Equal(0.25m, fallback.UsedRatio);

        var customPrefs = new Preferences { WarningEnabled = true, WarningMode = "amount", WarningAmount = 500m };
        var custom = QuotaForecasting.PacingWithDefault(data, customPrefs, now);
        Assert.NotNull(custom);
        Assert.False(custom!.IsDefaultBudget);
        Assert.Equal(500m, custom.Budget);
        Assert.Equal(0.5m, custom.UsedRatio);

        var savedNoAlertPrefs = new Preferences { WarningEnabled = false, WarningAmount = 950m };
        var savedNoAlert = QuotaForecasting.PacingWithDefault(data, savedNoAlertPrefs, now);
        Assert.NotNull(savedNoAlert);
        Assert.False(savedNoAlert!.IsDefaultBudget);
        Assert.Equal(950m, savedNoAlert.Budget);
    }
}
