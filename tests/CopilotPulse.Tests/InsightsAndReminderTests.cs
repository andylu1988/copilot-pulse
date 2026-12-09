using System;
using System.Text.Json;
using Xunit;

namespace CopilotPulse.Tests;

public sealed class InsightsAndReminderTests
{
    private static HistoryFrame Frame(DateTimeOffset at, decimal n, string login = "demo") => HistoryFrame.From(new Consumption
    {
        Ok = true,
        FetchedAt = at,
        Total = n,
        Accounts = new() { new Account { Name = "Test", Login = login, Cost = n } }
    }, 3600);

    [Fact]
    public void UsageInsightsRateDepletionAndComparisonInterval()
    {
        var now = new DateTimeOffset(2026, 10, 21, 12, 0, 0, TimeSpan.Zero);
        var frames = new[] { Frame(now.AddHours(-2), 10), Frame(now.AddHours(-1), 14), Frame(now, 20) };
        const string key = "Test\ndemo";

        var rate = UsageInsights.Rate(frames, key, now.AddDays(-1), now);
        Assert.NotNull(rate);
        Assert.Equal(5m, rate.PerHour);
        Assert.Equal(3, rate.Samples);
        Assert.Equal(now.AddHours(-2), rate.From);

        Assert.Equal(6m, UsageInsights.Rate(frames, key, now.AddHours(-1), now)?.PerHour);
        Assert.Null(UsageInsights.Rate(frames, "missing", now.AddDays(-1), now));
        Assert.Null(UsageInsights.Rate(new[] { frames[0], Frame(now, 20, "other") }, key, now.AddDays(-1), now));
        Assert.Null(UsageInsights.Rate(new[] { frames[0], Frame(now.AddHours(-1), 9), frames[2] }, key, now.AddDays(-1), now));
        Assert.Null(UsageInsights.Rate(new[] { frames[2] }, key, now.AddDays(-1), now));
        Assert.Null(UsageInsights.Rate(new[] { Frame(now.AddSeconds(-30), 10), frames[2] }, key, now.AddDays(-1), now));
        Assert.Null(UsageInsights.Rate(new[] { frames[2], Frame(now.AddHours(1), 30) }, key, now.AddDays(-1), now));

        var boundary = new DateTimeOffset(2026, 11, 1, 0, 30, 0, TimeSpan.Zero);
        Assert.Equal(6m, UsageInsights.Rate(new[] { Frame(boundary.AddHours(-1), 200), Frame(boundary.AddMinutes(-30), 1), Frame(boundary, 4) }, key, boundary.AddDays(-1), boundary)?.PerHour);

        Assert.Equal(now.AddHours(2), UsageInsights.Depletion(10, rate, now));
        Assert.Equal(now, UsageInsights.Depletion(0, null, now));
        Assert.Null(UsageInsights.Depletion(10, null, now));
        Assert.Null(UsageInsights.Depletion(10, new UsageRate(0, now.AddHours(-1), now, 2), now));
        Assert.Null(UsageInsights.Depletion(decimal.MaxValue, new UsageRate(0.000001m, now.AddHours(-1), now, 2), now));
        Assert.Null(UsageInsights.Depletion(decimal.MaxValue, new UsageRate(1, now.AddHours(-1), now, 2), now));

        var interval = UsageInsights.Interval(new MeasurementTask { StartUtc = now.AddHours(-2), EndUtc = now.AddHours(-1) }, frames, now);
        Assert.Equal(4m, interval.Delta);
        Assert.Equal(2, interval.Samples);
        Assert.Equal(TimeSpan.FromHours(1), interval.Duration);
        Assert.Equal(4m, interval.PeakChange);
    }

    [Fact]
    public void ReminderPolicyCooldownQuietHoursAndNormalization()
    {
        var now = new DateTimeOffset(2026, 10, 21, 12, 0, 0, TimeSpan.Zero);
        var p = new Preferences { ReminderRepeatMinutes = 60 };
        var state = new ReminderState();

        Assert.True(ReminderPolicy.Due(state, "event", p, now));
        Assert.False(ReminderPolicy.Due(JsonSerializer.Deserialize<ReminderState>(JsonSerializer.Serialize(state))!, "event", p, now.AddMinutes(59)));
        Assert.True(ReminderPolicy.Due(state, "event", p, now.AddHours(1)));
        Assert.False(ReminderPolicy.Due(state, "event", p, now.AddDays(2), once: true));

        p.NotificationsSilent = true;
        Assert.False(ReminderPolicy.Due(state, "muted", p, now));
        Assert.False(state.Sent.ContainsKey("muted"));

        p.NotificationsSilent = false;
        p.QuietHoursEnabled = true;
        p.QuietStartHour = 22;
        p.QuietEndHour = 8;
        var local = new DateTimeOffset(2026, 10, 21, 23, 0, 0, TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 10, 21, 23, 0, 0)));
        Assert.True(ReminderPolicy.Muted(p, local));
        Assert.False(ReminderPolicy.Muted(p, local.AddHours(9)));

        p.QuietStartHour = 9;
        p.QuietEndHour = 17;
        Assert.True(ReminderPolicy.Muted(p, local.AddHours(-11)));
        Assert.False(ReminderPolicy.Muted(p, local));

        p.QuietStartHour = p.QuietEndHour = 0;
        Assert.True(ReminderPolicy.Muted(p, local));

        p.QuietHoursEnabled = false;
        p.ReminderRepeatMinutes = 0;
        Assert.False(ReminderPolicy.Due(state, "event", p, now.AddDays(30)));

        p.QuietStartHour = -1;
        p.QuietEndHour = 99;
        p.ResetReminderHours = 0;
        p.SamplingReminderMinutes = 500;
        p.ReminderRepeatMinutes = 7;
        SettingsPolicy.Normalize(p);
        Assert.Equal(0, p.QuietStartHour);
        Assert.Equal(23, p.QuietEndHour);
        Assert.Equal(1, p.ResetReminderHours);
        Assert.Equal(120, p.SamplingReminderMinutes);
        Assert.Equal(60, p.ReminderRepeatMinutes);
    }

    [Fact]
    public void ReminderCoordinatorEvaluatesAlertsRecoveryInterruptionAndReset()
    {
        var now = DateTimeOffset.UtcNow;
        var prefs = new Preferences
        {
            WarningEnabled = true,
            WarningMode = "amount",
            WarningAmount = 100m,
            RecoveryReminder = true,
            SamplingReminder = true,
            SamplingReminderMinutes = 10,
            ReminderRepeatMinutes = 60,
            ResetReminder = false
        };
        var state = new ReminderState();
        var warnings = new UsageWarnings();

        var high = new Consumption
        {
            Ok = true,
            Total = 120m,
            FetchedAt = now,
            Accounts = new() { new Account { Name = "Enterprise", Cost = 120m } }
        };

        var alertResult = ReminderCoordinator.Evaluate(
            new ReminderEvaluationInput(high, "Threshold exceeded", now, now, false, TimeZoneInfo.Utc),
            state, prefs, warnings);
        Assert.True(alertResult.StateDirty);
        Assert.Single(alertResult.Notifications);
        Assert.True(alertResult.Notifications[0].IsWarning);
        Assert.Equal("Threshold exceeded", alertResult.Notifications[0].Body);

        var repeatResult = ReminderCoordinator.Evaluate(
            new ReminderEvaluationInput(high, "Threshold exceeded", now.AddMinutes(5), now, false, TimeZoneInfo.Utc),
            state, prefs, warnings);
        Assert.False(repeatResult.StateDirty);
        Assert.Empty(repeatResult.Notifications);

        var recovered = new Consumption
        {
            Ok = true,
            Total = 80m,
            FetchedAt = now.AddSeconds(10),
            Accounts = new() { new Account { Name = "Enterprise", Cost = 80m } }
        };
        var clearResult = ReminderCoordinator.Evaluate(
            new ReminderEvaluationInput(recovered, "", now.AddSeconds(10), now, false, TimeZoneInfo.Utc),
            state, prefs, warnings);
        Assert.True(clearResult.StateDirty);
        Assert.Single(clearResult.Notifications);
        Assert.False(clearResult.Notifications[0].IsWarning);
        Assert.Contains("recovery:", clearResult.Notifications[0].Key);

        var staleTime = now.AddMinutes(15);
        var interruptedResult = ReminderCoordinator.Evaluate(
            new ReminderEvaluationInput(recovered, "", staleTime, now, false, TimeZoneInfo.Utc),
            state, prefs, warnings);
        Assert.True(interruptedResult.StateDirty);
        Assert.True(state.SamplingInterrupted);
        Assert.Single(interruptedResult.Notifications);
        Assert.Contains("sampling:", interruptedResult.Notifications[0].Key);

        var resumedData = new Consumption
        {
            Ok = true,
            Total = 85m,
            FetchedAt = staleTime,
            Accounts = new() { new Account { Name = "Enterprise", Cost = 85m } }
        };
        var resumedResult = ReminderCoordinator.Evaluate(
            new ReminderEvaluationInput(resumedData, "", staleTime, now, false, TimeZoneInfo.Utc),
            state, prefs, warnings);
        Assert.True(resumedResult.StateDirty);
        Assert.False(state.SamplingInterrupted);
        Assert.Single(resumedResult.Notifications);
        Assert.Contains("sampling-recovered:", resumedResult.Notifications[0].Key);

        prefs.ResetReminder = true;
        prefs.ResetReminderHours = 24;
        var nextReset = HistoryRanges.Start("month", now).AddMonths(1);
        var nearReset = nextReset.AddHours(-2);
        var resetResult = ReminderCoordinator.Evaluate(
            new ReminderEvaluationInput(null, "", nearReset, nearReset, true, TimeZoneInfo.Utc),
            state, prefs, warnings);
        Assert.True(resetResult.StateDirty);
        Assert.Single(resetResult.Notifications);
        Assert.Contains("reset:", resetResult.Notifications[0].Key);

        prefs.NotificationsSilent = true;
        var silentResult = ReminderCoordinator.Evaluate(
            new ReminderEvaluationInput(null, "", nearReset.AddMinutes(1), nearReset, true, TimeZoneInfo.Utc),
            state, prefs, warnings);
        Assert.False(silentResult.StateDirty);
        Assert.Empty(silentResult.Notifications);
    }
}
