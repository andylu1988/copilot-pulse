using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace CopilotPulse.Tests;

public sealed class ForecastTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 21, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Mid = new(2026, 10, 16, 12, 0, 0, TimeSpan.Zero);

    private static Account MakeAccount(decimal cost = 80, decimal? limit = 100, double percent = 80) =>
        new() { Name = "Test", Login = "demo", Cost = cost, Limit = limit, Percent = percent };

    private static HistoryFrame Frame(DateTimeOffset t, decimal cost) =>
        HistoryFrame.From(new Consumption { Ok = true, FetchedAt = t, Accounts = new() { MakeAccount(cost) }, Total = cost }, 60);

    private static Consumption Overall(decimal total = 500) => new()
    {
        Ok = true,
        FetchedAt = Mid,
        Total = total,
        Accounts = new() { MakeAccount(200, null, 20), MakeAccount(300, null, 30) }
    };

    [Fact]
    public void MonthlyOverallAlertThresholdsAndLimits()
    {
        var settings = new Preferences { WarningMode = "amount", WarningAmount = 2000, WarningEnabled = true };
        QuotaForecast T(Consumption? source = null) => QuotaForecasting.MonthlyOverall(source ?? Overall(), Mid, 60, settings);

        var t1 = T();
        Assert.Equal(2000m, t1.Target);
        Assert.Equal(1500m, t1.Remaining);
        Assert.Equal(75m, t1.RemainingPercent);
        Assert.False(t1.DepletesBeforeReset);
        Assert.True(t1.UsesAlertThreshold);

        settings.WarningAmount = 600;
        var t2 = T();
        Assert.True(t2.DepletesBeforeReset);
        Assert.Equal(new DateTimeOffset(2026, 10, 19, 14, 24, 0, TimeSpan.Zero), t2.Depletion);

        var capped = Overall();
        capped.Accounts.ForEach(a => a.Limit = 10000);
        Assert.Equal(600m, T(capped).Target);

        settings.WarningEnabled = false;
        Assert.Equal(600m, T().Target);
        Assert.True(T().DepletesBeforeReset);

        settings.WarningAmount = 500;
        var exhausted = T();
        Assert.True(exhausted.Exhausted);
        Assert.Equal(0m, exhausted.Remaining);

        settings.WarningAmount = 1000;
        var atReset = T();
        Assert.True(atReset.DepletesBeforeReset);
        Assert.Equal(atReset.Reset, atReset.Depletion);

        settings.WarningMode = "percent";
        settings.WarningPercent = 80;
        var pctNoCap = T();
        Assert.Null(pctNoCap.Target);
        Assert.Null(pctNoCap.DepletesBeforeReset);
        Assert.Equal(16000m, T(capped).Target);

        capped.Accounts.ForEach(a => a.Limit = 0);
        var zeroCap = T(capped);
        Assert.True(zeroCap.Exhausted);
        Assert.Equal(0m, zeroCap.RemainingPercent);
    }

    [Fact]
    public void MonthlyOverallProjectionsEdgeCasesAndStaleness()
    {
        var overall = Overall();
        var monthly = QuotaForecasting.MonthlyOverall(overall, Mid);
        Assert.Equal(ForecastState.Ready, monthly.State);
        Assert.Equal(1000m, monthly.ProjectedCost);
        Assert.Equal(1500m, QuotaForecasting.MonthlyOverall(Overall(750), Mid).ProjectedCost);
        Assert.Null(monthly.RemainingPercent);
        Assert.Null(monthly.DepletesBeforeReset);

        overall.Accounts[0].Limit = 200;
        overall.Accounts[1].Limit = 400;
        monthly = QuotaForecasting.MonthlyOverall(overall, Mid);
        Assert.Equal(100m, monthly.Remaining);
        Assert.True(monthly.DepletesBeforeReset);
        Assert.Equal(new DateTimeOffset(2026, 10, 19, 14, 24, 0, TimeSpan.Zero), monthly.Depletion);

        overall.Accounts[1].Limit = null;
        Assert.Null(QuotaForecasting.MonthlyOverall(overall, Mid).Remaining);
        Assert.Equal(0m, QuotaForecasting.MonthlyOverall(Overall(0), Mid).ProjectedCost);

        var startSample = Overall();
        startSample.FetchedAt = new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);
        Assert.Equal(ForecastState.Insufficient, QuotaForecasting.MonthlyOverall(startSample, startSample.FetchedAt).State);
        Assert.Equal(ForecastState.WrongMonth, QuotaForecasting.MonthlyOverall(startSample, new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero)).State);

        overall = Overall();
        Assert.Equal(ForecastState.Stale, QuotaForecasting.MonthlyOverall(overall, Mid.AddHours(1)).State);
        Assert.Equal(1000m, QuotaForecasting.MonthlyOverall(overall, Mid.AddMinutes(1)).ProjectedCost);
        Assert.Equal(ForecastState.Ready, QuotaForecasting.MonthlyOverall(overall, Mid.AddMinutes(10), 900).State);
        Assert.Equal(ForecastState.InvalidReading, QuotaForecasting.MonthlyOverall(overall, Mid.AddMinutes(-1)).State);

        overall.Total = -1;
        Assert.Equal(ForecastState.InvalidReading, QuotaForecasting.MonthlyOverall(overall, Mid).State);

        overall = Overall();
        overall.FetchedAt = Mid.ToOffset(TimeSpan.FromHours(8));
        Assert.Equal(1000m, QuotaForecasting.MonthlyOverall(overall, Mid).ProjectedCost);

        overall.FetchedAt = new DateTimeOffset(2028, 2, 15, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal(1000m, QuotaForecasting.MonthlyOverall(overall, overall.FetchedAt).ProjectedCost);
    }

    [Fact]
    public void PerAccountQuotaForecastingBuild()
    {
        var history = Enumerable.Range(0, 61).Select(i => Frame(Now.AddMinutes(i - 60), 70 + i / 6m)).ToArray();
        QuotaForecast B(Account a, DateTimeOffset? at = null, DateTimeOffset? clock = null, IReadOnlyList<HistoryFrame>? h = null) =>
            QuotaForecasting.Build(h ?? history, a, at ?? Now, (at ?? Now).AddHours(-1), clock ?? Now);

        var normal = B(MakeAccount());
        Assert.Equal(20m, normal.Remaining);
        Assert.True(normal.DailyAllowance > 0);
        Assert.False(normal.PercentEstimate);
        Assert.Equal(ForecastState.Ready, normal.State);
        Assert.Equal(Now.AddHours(2), normal.Depletion);
        Assert.Equal(2600m, normal.ProjectedCost);
        Assert.Equal(2600m, normal.ProjectedPercent);

        var standard = B(MakeAccount(80, null, 8));
        Assert.Equal(ForecastState.Ready, standard.State);
        Assert.True(standard.PercentEstimate);
        Assert.Null(standard.Remaining);
        Assert.Equal(92m, standard.RemainingPercent);
        Assert.Equal(260m, standard.ProjectedPercent);
        Assert.Equal(Now.AddHours(92), standard.Depletion);
        Assert.Null(standard.DailyAllowance);
        Assert.True(standard.DailyPercentAllowance > 0);

        var zero = B(MakeAccount(0, null, 0), h: new[] { Frame(Now.AddHours(-1), 0), Frame(Now, 0) });
        Assert.Null(zero.DepletesBeforeReset);
        Assert.Null(zero.ProjectedPercent);
        Assert.Equal(0m, zero.ProjectedCost);
        Assert.Null(B(MakeAccount(80, null, 0.01)).ProjectedPercent);

        var tiny = B(MakeAccount(80, 1000000000, 0), h: new[] { Frame(Now.AddHours(-1), 79.999m), Frame(Now, 80) });
        Assert.False(tiny.DepletesBeforeReset);
        Assert.Null(tiny.Depletion);

        var exhausted = B(MakeAccount(110, 100, 110));
        Assert.True(exhausted.Exhausted);
        Assert.Equal(0m, exhausted.Remaining);
        Assert.Equal(Now, exhausted.Depletion);
        Assert.True(B(MakeAccount(0, 0, 0), h: new[] { Frame(Now.AddHours(-1), 0) }).Exhausted);
        Assert.True(B(MakeAccount(110), h: Array.Empty<HistoryFrame>()).Exhausted);

        var flat = B(MakeAccount(), h: new[] { Frame(Now.AddHours(-1), 80), Frame(Now, 80) });
        Assert.False(flat.DepletesBeforeReset);
        Assert.Equal(80m, flat.ProjectedCost);

        var stale = B(MakeAccount(), clock: Now.AddMinutes(10));
        Assert.Equal(ForecastState.Stale, stale.State);
        Assert.Null(stale.Depletion);

        Assert.Equal(normal.Depletion, B(MakeAccount(), clock: Now.AddMinutes(1)).Depletion);
        Assert.Equal(ForecastState.InvalidReading, B(MakeAccount(), at: Now.AddMinutes(1)).State);
        Assert.Equal(ForecastState.WrongMonth, B(MakeAccount(), at: new DateTimeOffset(2026, 9, 30, 23, 59, 0, TimeSpan.Zero)).State);
        Assert.Equal(normal.Depletion, B(MakeAccount(), h: history.Take(60).ToArray()).Depletion);
        Assert.Equal(ForecastState.Correction, B(MakeAccount(60)).State);
        Assert.Equal(ForecastState.MissingAccount, B(MakeAccount(), h: new[] { HistoryFrame.From(new Consumption { FetchedAt = Now.AddMinutes(-5), Accounts = new() { new Account { Name = "Other" } } }, 60) }).State);
        Assert.Equal(ForecastState.Insufficient, B(MakeAccount(), h: Array.Empty<HistoryFrame>()).State);

        var gap = B(MakeAccount(), h: new[] { Frame(Now.AddHours(-1), 70) });
        Assert.True(gap.HasGaps);
        Assert.Equal(10m, gap.Rate?.PerHour);

        var end = new DateTimeOffset(2026, 10, 31, 23, 0, 0, TimeSpan.Zero);
        var exact = QuotaForecasting.Build(new[] { Frame(end.AddHours(-1), 60) }, MakeAccount(), end, end.AddHours(-1), end);
        Assert.False(exact.DepletesBeforeReset);
        Assert.Equal(end.AddHours(1), exact.Reset);

        var utcBoundary = new DateTimeOffset(2026, 11, 1, 8, 30, 0, TimeSpan.FromHours(8));
        var reset = QuotaForecasting.Build(new[] { Frame(utcBoundary.AddHours(-1), 900), Frame(utcBoundary.AddMinutes(-30), 0) }, MakeAccount(5), utcBoundary, utcBoundary.AddHours(-1), utcBoundary);
        Assert.Equal(ForecastState.Ready, reset.State);
        Assert.Equal(10m, reset.Rate?.PerHour);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), reset.Reset);

        Assert.Equal(ForecastState.Ready, QuotaForecasting.Build(history, MakeAccount(), Now, Now.AddHours(-1), Now.AddMinutes(10), 900).State);
        Assert.Equal(normal.Depletion, B(MakeAccount(), h: history.Concat(new[] { Frame(Now.AddHours(1), 999) }).ToArray()).Depletion);
    }
}
