using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace CopilotPulse.Tests;

public sealed class EnhancementsV117Tests : IDisposable
{
    private readonly TestWorkspace ws = new();

    public void Dispose()
    {
        UiText.Language = "zh-CN";
        PlatformRuntime.SetSessionLocked(false);
        ws.Dispose();
    }

    [Fact]
    public void UsageProgressPolicyHidesMissingQuotaClutterWhenWarningsDisabled()
    {
        var now = new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);
        var standardOnly = new Consumption
        {
            Ok = true,
            Total = 120.57m,
            FetchedAt = now,
            Accounts = new()
            {
                new Account { Name = "MSFT A", Login = "a", Cost = 83.34m, Limit = null, LimitLabel = "Standard", Percent = 0.83 },
                new Account { Name = "MSFT B", Login = "b", Cost = 37.23m, Limit = null, LimitLabel = "Standard", Percent = 0.37 }
            }
        };

        var prefsDisabled = new Preferences { WarningEnabled = false, WarningMode = "percent" };
        var hidden = UsageProgressPolicy.Format(standardOnly, prefsDisabled, now, v => "$" + v.ToString("0.00"));
        Assert.Equal("", hidden.FullText);
        Assert.Equal("", hidden.MiniText);

        var prefsPercentEnabled = new Preferences { WarningEnabled = true, WarningMode = "percent" };
        var guided = UsageProgressPolicy.Format(standardOnly, prefsPercentEnabled, now, v => "$" + v.ToString("0.00"));
        Assert.Contains("金额阈值", guided.FullText);
        Assert.Equal("配额百分比 —", guided.MiniText);

        var numeric = new Consumption
        {
            Ok = true,
            Total = 1200m,
            FetchedAt = now,
            Accounts = new() { new Account { Name = "Num", Login = "n", Cost = 1200m, Limit = 100000m } }
        };
        var numericResult = UsageProgressPolicy.Format(numeric, prefsDisabled, now, v => "$" + v.ToString("0.00"));
        Assert.Contains("1.20%", numericResult.FullText);
        Assert.Contains("1.20%", numericResult.MiniText);

        var lastMonth = new Consumption
        {
            Ok = true,
            Total = 50m,
            FetchedAt = now.AddMonths(-1),
            Accounts = standardOnly.Accounts
        };
        var cachedResult = UsageProgressPolicy.Format(lastMonth, prefsDisabled, now, v => "$" + v.ToString("0.00"));
        Assert.Equal("上月缓存", cachedResult.FullText);
    }

    [Fact]
    public void RecentSpikeDeltaAndBurnRateRespectMonthBoundariesAndCorrections()
    {
        var now = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
        var frames = new List<HistoryFrame>
        {
            new() { Time = now.AddMinutes(-90), Period = "2026-12", Total = 100m, Accounts = new() },
            new() { Time = now.AddMinutes(-30), Period = "2026-12", Total = 110m, Accounts = new() },
            new() { Time = now.AddMinutes(-15), Period = "2026-12", Total = 115m, Accounts = new() },
            new() { Time = now, Period = "2026-12", Total = 135m, Accounts = new() }
        };

        Assert.Equal(20m, UsageInsights.RecentSpikeDelta(frames, 15, now));
        var rate = UsageInsights.RecentTotalRate(frames, TimeSpan.FromHours(1), now);
        Assert.NotNull(rate);
        Assert.Equal(50m, rate!.PerHour);
        Assert.Equal(3, rate.Samples);

        var negative = new List<HistoryFrame>
        {
            new() { Time = now.AddMinutes(-30), Period = "2026-12", Total = 120m, Accounts = new() },
            new() { Time = now, Period = "2026-12", Total = 90m, Accounts = new() }
        };
        Assert.Null(UsageInsights.RecentTotalRate(negative, TimeSpan.FromHours(1), now));
    }

    [Fact]
    public void ReminderCoordinatorTriggersSpikeAlertsAndRespectsPrivacy()
    {
        var now = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
        var data = new Consumption { Ok = true, Total = 135m, FetchedAt = now, Accounts = new() };
        var prefs = new Preferences
        {
            SpikeAlertEnabled = true,
            SpikeWindowMinutes = 15,
            SpikeAmount = 15m,
            HideAmounts = false,
            ReminderRepeatMinutes = 60
        };
        var state = new ReminderState();
        var warnings = new UsageWarnings();

        var hit = ReminderCoordinator.Evaluate(
            new ReminderEvaluationInput(data, "", now, now.AddHours(-1), false, TimeZoneInfo.Utc, SpikeDelta: 20m),
            state,
            prefs,
            warnings);
        var note = Assert.Single(hit.Notifications);
        Assert.Contains("用量突增警告", note.Title);
        Assert.Contains("$20.00", note.Body);

        var cooledDown = ReminderCoordinator.Evaluate(
            new ReminderEvaluationInput(data, "", now.AddMinutes(10), now.AddHours(-1), false, TimeZoneInfo.Utc, SpikeDelta: 25m),
            state,
            prefs,
            warnings);
        Assert.Empty(cooledDown.Notifications);

        prefs.HideAmounts = true;
        prefs.SpikeAmount = 10m; // new alert key so cooldown resets
        var laterData = new Consumption { Ok = true, Total = 160m, FetchedAt = now.AddMinutes(11), Accounts = new() };
        var hiddenHit = ReminderCoordinator.Evaluate(
            new ReminderEvaluationInput(laterData, "", now.AddMinutes(11), now.AddHours(-1), false, TimeZoneInfo.Utc, SpikeDelta: 25m),
            state,
            prefs,
            warnings);
        var privateNote = Assert.Single(hiddenHit.Notifications);
        Assert.DoesNotContain("$", privateNote.Body);
    }

    [Fact]
    public void BudgetPacingComputesStatusesAndGuards()
    {
        var midMonth = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
        var data = new Consumption { Ok = true, Total = 600m, FetchedAt = midMonth, Accounts = new() };

        var percentPrefs = new Preferences { WarningEnabled = true, WarningMode = "percent", WarningAmount = 1000m };
        Assert.Null(QuotaForecasting.Pacing(data, percentPrefs, midMonth));

        var disabledPrefs = new Preferences { WarningEnabled = false, WarningMode = "amount", WarningAmount = 1000m };
        Assert.Null(QuotaForecasting.Pacing(data, disabledPrefs, midMonth));

        var aheadPrefs = new Preferences { WarningEnabled = true, WarningMode = "amount", WarningAmount = 1000m };
        var ahead = QuotaForecasting.Pacing(data, aheadPrefs, midMonth);
        Assert.NotNull(ahead);
        Assert.Equal("ahead", ahead!.Status);
        Assert.Equal(400m, ahead.Remaining);
        Assert.True(ahead.DailyAllowanceRemaining > 0m);

        var under = QuotaForecasting.Pacing(new Consumption { Ok = true, Total = 200m, FetchedAt = midMonth, Accounts = new() }, aheadPrefs, midMonth);
        Assert.Equal("under", under!.Status);

        var exceeded = QuotaForecasting.Pacing(new Consumption { Ok = true, Total = 1050m, FetchedAt = midMonth, Accounts = new() }, aheadPrefs, midMonth);
        Assert.Equal("exceeded", exceeded!.Status);
        Assert.Equal(0m, exceeded.Remaining);
    }

    [Fact]
    public void TaskAggregationSummarizesGroupedTemplates()
    {
        var start = new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero);
        var tasks = new[]
        {
            new MeasurementTask { Name = "Code Review", StartUtc = start, EndUtc = start.AddHours(1) },
            new MeasurementTask { Name = "  code review ", StartUtc = start.AddHours(2), EndUtc = start.AddHours(4) },
            new MeasurementTask { Name = "Quick Note", StartUtc = start.AddHours(5), EndUtc = start.AddHours(5).AddSeconds(30) }
        };
        var frames = new List<HistoryFrame>
        {
            new() { Time = start, Period = "2026-12", Total = 10m },
            new() { Time = start.AddHours(1), Period = "2026-12", Total = 16m },
            new() { Time = start.AddHours(2), Period = "2026-12", Total = 20m },
            new() { Time = start.AddHours(4), Period = "2026-12", Total = 32m },
            new() { Time = start.AddHours(5), Period = "2026-12", Total = 40m },
            new() { Time = start.AddHours(5).AddSeconds(30), Period = "2026-12", Total = 41m }
        };

        var summaries = TaskAggregation.Summarize(tasks, frames, start.AddHours(6));
        Assert.Equal(2, summaries.Count);

        var review = summaries[0];
        Assert.Equal("Code Review", review.Name);
        Assert.Equal(2, review.RunCount);
        Assert.Equal(TimeSpan.FromHours(3), review.TotalDuration);
        Assert.Equal(18m, review.TotalDelta);
        Assert.Equal(9m, review.AverageDelta);
        Assert.Equal(6m, review.RatePerHour);

        var quick = summaries[1];
        Assert.Equal(1m, quick.TotalDelta);
        Assert.Null(quick.RatePerHour); // below 1 minute duration
    }

    [Fact]
    public async Task IntegrationServiceRedactsSummaryValidatesAndPostsWebhooks()
    {
        var now = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
        var data = new Consumption
        {
            Ok = true,
            Total = 123.45m,
            FetchedAt = now,
            Accounts = new() { new Account { Name = "Secret Org", Login = "secret-login", Cost = 123.45m } }
        };
        var prefs = new Preferences { HideAmounts = true };
        var task = new MeasurementTask { Name = "Sprint Review", StartUtc = now.AddMinutes(-20) };

        var snapshot = IntegrationService.BuildStatusSummary(data, "live", prefs, 12.3m, 4.5m, task, 2.1m, true, now);
        Assert.Null(snapshot.MonthTotal);
        Assert.Null(snapshot.TodayDelta);
        Assert.Null(snapshot.BurnRatePerHour);
        Assert.Null(snapshot.ActiveTaskDelta);
        Assert.True(snapshot.WarningActive);
        Assert.True(snapshot.HideAmounts);

        IntegrationService.WriteStatusSummary(ws.Root, snapshot);
        string written = File.ReadAllText(ws.SubPath("status-summary.json"));
        Assert.DoesNotContain("Secret Org", written);
        Assert.DoesNotContain("secret-login", written);
        Assert.DoesNotContain("123.45", written);

        Assert.True(SettingsPolicy.IsValidWebhookUrl("https://hooks.example.test/webhook"));
        Assert.True(SettingsPolicy.IsValidWebhookUrl("http://localhost:8080/hook"));
        Assert.True(SettingsPolicy.IsValidWebhookUrl("http://127.0.0.1:9000/hook"));
        Assert.False(SettingsPolicy.IsValidWebhookUrl("http://hooks.example.test/insecure"));
        Assert.False(SettingsPolicy.IsValidWebhookUrl("file:///C:/secret.txt"));

        string? capturedBody = null;
        var okHandler = new StubHttpMessageHandler(req =>
        {
            capturedBody = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var okClient = new HttpClient(okHandler);
        var (ok, _) = await IntegrationService.SendWebhookAsync(
            "https://hooks.example.test/ok",
            "spike:1",
            "Title",
            "Body",
            true,
            now,
            okClient);
        Assert.True(ok);
        Assert.NotNull(capturedBody);
        using var doc = JsonDocument.Parse(capturedBody!);
        Assert.Equal("spike:1", doc.RootElement.GetProperty("event").GetString());
        Assert.Equal("warning", doc.RootElement.GetProperty("severity").GetString());

        var failHandler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        using var failClient = new HttpClient(failHandler);
        var (failedOk, failedMsg) = await IntegrationService.SendWebhookAsync(
            "https://hooks.example.test/fail",
            "spike:2",
            "Title",
            "Body",
            true,
            now,
            failClient);
        Assert.False(failedOk);
        Assert.Contains("500", failedMsg);
    }

    [Fact]
    public void SessionLockNormalizationAndRuntimeCopyExclusionBehaveAsExpected()
    {
        Assert.Equal(0, PlatformRuntime.EffectiveFps(60, false, true, false, Architecture.Arm64, false, false, isSessionLocked: true));

        int events = 0;
        void Handler(bool _) => events++;
        PlatformRuntime.SessionStateChanged += Handler;
        try
        {
            PlatformRuntime.SetSessionLocked(true);
            PlatformRuntime.SetSessionLocked(true);
            Assert.True(PlatformRuntime.SessionLocked);
            PlatformRuntime.SetSessionLocked(false);
            Assert.False(PlatformRuntime.SessionLocked);
            Assert.Equal(2, events);
        }
        finally
        {
            PlatformRuntime.SessionStateChanged -= Handler;
            PlatformRuntime.SetSessionLocked(false);
        }

        var p = new Preferences
        {
            MiniSecondaryMetric = "rate",
            SpikeWindowMinutes = 999,
            SpikeAmount = -5m,
            WebhookUrl = "  https://hooks.example.test/hook  "
        };
        SettingsPolicy.Normalize(p);
        Assert.Equal("rate", p.MiniSecondaryMetric);
        Assert.Equal(15, p.SpikeWindowMinutes);
        Assert.Equal(0.01m, p.SpikeAmount);
        Assert.Equal("https://hooks.example.test/hook", p.WebhookUrl);
        Assert.True(UpdatePolicy.ShouldExcludeFromRuntimeCopy("status-summary.json", isDirectory: false));
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> respond;
        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => this.respond = respond;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
