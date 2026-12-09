using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace CopilotPulse.Tests;

public sealed class HistoryAndMigrationTests : IDisposable
{
    private readonly TestWorkspace ws = new();
    private static readonly DateTimeOffset Start = new(2026, 9, 17, 10, 0, 0, TimeSpan.FromHours(8));

    public void Dispose() => ws.Dispose();

    private (HistoryRepository Repository, IReadOnlyList<HistoryFrame> Samples, IReadOnlyList<HistoryPoint> Series) CreateBaselineHistory(string name = "hist")
    {
        var repository = new HistoryRepository(ws.SubPath(name));
        repository.Record(TestWorkspace.Sample(Start, 10), 60);
        repository.Record(TestWorkspace.Sample(Start.AddMinutes(1), 10), 60);
        repository.Record(TestWorkspace.Sample(Start.AddMinutes(2), 10.25m), 60);
        repository.Record(TestWorkspace.Sample(Start.AddMinutes(3), 10.14m), 60);
        var samples = repository.ReadRange(Start, Start.AddHours(1));
        var series = HistoryMath.Series(samples, null);
        return (repository, samples, series);
    }

    [Fact]
    public void FailedAndDuplicateSamplesAreHandledCorrectly()
    {
        var repository = new HistoryRepository(ws.SubPath("dedup"));
        Assert.False(repository.Record(TestWorkspace.Sample(Start, 10, false), 60));
        Assert.True(repository.Record(TestWorkspace.Sample(Start, 10), 60));
        Assert.Equal(Start, repository.ReadLatest()!.Time);
        Assert.False(repository.Record(TestWorkspace.Sample(Start, 10), 60));
        Assert.True(repository.Record(TestWorkspace.Sample(Start.AddMinutes(1), 10), 60));
        Assert.False(new HistoryRepository(repository.DirectoryPath).Record(TestWorkspace.Sample(Start.AddMinutes(1), 10), 60));
    }

    [Fact]
    public void DecimalSeriesDeltasAndReadRangeWindow()
    {
        var (repository, _, series) = CreateBaselineHistory();
        Assert.Equal(10.25m, series[2].Value);
        Assert.Equal(0.25m, series[2].Delta);
        Assert.Equal(-0.11m, series[3].Delta);
        Assert.Equal(0m, series[1].Delta);
        Assert.Equal(0.14m, HistoryMath.NetChange(series));
        Assert.Single(repository.ReadRange(Start.AddSeconds(30), Start.AddSeconds(90)));
        Assert.Null(series[0].Delta);
    }

    [Fact]
    public void NearestIndexBinarySearchAndBoundaryClamping()
    {
        var (_, _, series) = CreateBaselineHistory("nearest");
        Assert.Equal(-1, HistoryMath.NearestIndex(Array.Empty<HistoryPoint>(), Start.ToUnixTimeMilliseconds(), Start.ToUnixTimeMilliseconds(), Start.AddMinutes(3).ToUnixTimeMilliseconds()));
        Assert.Equal(-1, HistoryMath.NearestIndex(series, Start.ToUnixTimeMilliseconds(), Start.AddMinutes(2).ToUnixTimeMilliseconds(), Start.AddMinutes(1).ToUnixTimeMilliseconds()));
        Assert.Equal(-1, HistoryMath.NearestIndex(series, Start.AddSeconds(30).ToUnixTimeMilliseconds(), Start.AddSeconds(10).ToUnixTimeMilliseconds(), Start.AddSeconds(50).ToUnixTimeMilliseconds()));
        Assert.Equal(-1, HistoryMath.NearestIndex(series, Start.AddMinutes(10).ToUnixTimeMilliseconds(), Start.AddMinutes(5).ToUnixTimeMilliseconds(), Start.AddMinutes(15).ToUnixTimeMilliseconds()));
        Assert.Equal(0, HistoryMath.NearestIndex(series, Start.AddSeconds(-30).ToUnixTimeMilliseconds(), Start.ToUnixTimeMilliseconds(), Start.AddMinutes(3).ToUnixTimeMilliseconds()));
        Assert.Equal(3, HistoryMath.NearestIndex(series, Start.AddMinutes(5).ToUnixTimeMilliseconds(), Start.ToUnixTimeMilliseconds(), Start.AddMinutes(3).ToUnixTimeMilliseconds()));
        Assert.Equal(2, HistoryMath.NearestIndex(series, Start.AddMinutes(2).ToUnixTimeMilliseconds(), Start.ToUnixTimeMilliseconds(), Start.AddMinutes(3).ToUnixTimeMilliseconds()));
        Assert.Equal(0, HistoryMath.NearestIndex(series, Start.AddSeconds(30).ToUnixTimeMilliseconds(), Start.ToUnixTimeMilliseconds(), Start.AddMinutes(3).ToUnixTimeMilliseconds()));
        Assert.Equal(1, HistoryMath.NearestIndex(series, Start.AddSeconds(45).ToUnixTimeMilliseconds(), Start.ToUnixTimeMilliseconds(), Start.AddMinutes(3).ToUnixTimeMilliseconds()));
        Assert.Equal(1, HistoryMath.NearestIndex(series, Start.ToUnixTimeMilliseconds(), Start.AddMinutes(1).ToUnixTimeMilliseconds(), Start.AddMinutes(2).ToUnixTimeMilliseconds()));
        Assert.Equal(2, HistoryMath.NearestIndex(series, Start.AddMinutes(3).ToUnixTimeMilliseconds(), Start.AddMinutes(1).ToUnixTimeMilliseconds(), Start.AddMinutes(2).ToUnixTimeMilliseconds()));
    }

    [Fact]
    public void GapsSlowCadenceAndMonthRollover()
    {
        var spaced = new[] { HistoryFrame.From(TestWorkspace.Sample(Start, 10), 60), HistoryFrame.From(TestWorkspace.Sample(Start.AddHours(1), 20), 60) };
        var spacedSeries = HistoryMath.Series(spaced, null);
        Assert.True(spacedSeries[1].BreakBefore);
        Assert.Null(spacedSeries[1].Delta);

        var slow = new[] { HistoryFrame.From(TestWorkspace.Sample(Start, 10), 300), HistoryFrame.From(TestWorkspace.Sample(Start.AddMinutes(5), 11), 300) };
        Assert.Equal(1m, HistoryMath.Series(slow, null)[1].Delta);

        var rollover = new[]
        {
            HistoryFrame.From(TestWorkspace.Sample(new DateTimeOffset(2026, 9, 30, 23, 59, 0, TimeSpan.Zero), 999), 60),
            HistoryFrame.From(TestWorkspace.Sample(new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), 1), 60)
        };
        var rolloverSeries = HistoryMath.Series(rollover, null);
        Assert.Null(rolloverSeries[1].Delta);
        Assert.Null(HistoryMath.NetChange(rolloverSeries));
    }

    [Fact]
    public void JournalRecoveryMonthlyRolloverAndDiskError()
    {
        var (repository, _, _) = CreateBaselineHistory("recovery");
        File.AppendAllText(Path.Combine(repository.DirectoryPath, "2026-09.jsonl"), "{unfinished-tail");
        Assert.True(repository.Record(TestWorkspace.Sample(Start.AddMinutes(4), 10.15m), 60));
        Assert.Equal(5, new HistoryRepository(repository.DirectoryPath).ReadRange(Start, Start.AddHours(1)).Count);
        Assert.Equal(10.15m, new HistoryRepository(repository.DirectoryPath).ReadLatest()!.Total);

        var nextMonth = TestWorkspace.Sample(new DateTimeOffset(2026, 10, 1, 8, 0, 0, Start.Offset), 2);
        repository.Record(nextMonth, 60);
        Assert.Equal(2, Directory.GetFiles(repository.DirectoryPath, "*.jsonl").Length);
        Assert.Equal(6, repository.ReadRange(Start, nextMonth.FetchedAt).Count);
        Assert.Equal(6, repository.ReadAll().Count);
        Assert.Equal(new[] { "2026-10", "2026-09" }, repository.AvailableMonths());

        string blocked = ws.SubPath("not-a-directory");
        File.WriteAllText(blocked, "test");
        var unavailable = new HistoryRepository(blocked);
        Assert.False(unavailable.Record(TestWorkspace.Sample(Start, 1), 60));
        Assert.NotNull(unavailable.LastError);
    }

    [Fact]
    public void DataStorageMigrateMergesDeduplicatesBacksUpAndFastPaths()
    {
        string legacyOne = ws.SubPath("legacy-one");
        string legacyTwo = ws.SubPath("legacy-two");
        string shared = ws.SubPath("shared");
        var oldStore = new HistoryRepository(Path.Combine(legacyOne, "history"));
        oldStore.Record(TestWorkspace.Sample(Start, 1), 60);
        oldStore.Record(TestWorkspace.Sample(Start.AddMinutes(1), 2), 60);
        var newStore = new HistoryRepository(Path.Combine(legacyTwo, "history"));
        newStore.Record(TestWorkspace.Sample(Start.AddMinutes(1), 2), 60);
        newStore.Record(TestWorkspace.Sample(Start.AddMinutes(2), 3), 60);
        string originalJournal = File.ReadAllText(Path.Combine(legacyOne, "history", "2026-09.jsonl"));
        File.WriteAllText(Path.Combine(legacyOne, "preferences.json"), JsonSerializer.Serialize(new Preferences { Compact = true, SkinId = "forest", HistoryRange = "7d" }));

        var merged = DataStorage.Migrate(shared, new[] { legacyOne, legacyTwo });
        Assert.Equal(3, merged.Imported);
        Assert.Equal(3, merged.Total);
        Assert.Equal(originalJournal, File.ReadAllText(Path.Combine(legacyOne, "history", "2026-09.jsonl")));
        Assert.Equal("forest", JsonSerializer.Deserialize<Preferences>(File.ReadAllText(Path.Combine(shared, "preferences.json")), Store.Json)!.SkinId);

        string noLegacy = ws.SubPath("no-legacy");
        var emptyMigrate = DataStorage.Migrate(noLegacy, new[] { ws.SubPath("missing-legacy") });
        Assert.Equal(0, emptyMigrate.Imported);
        Assert.Equal(0, emptyMigrate.Total);
        Assert.Empty(emptyMigrate.Errors);

        string sharedJournal = File.ReadAllText(Path.Combine(shared, "history", "2026-09.jsonl"));
        DateTime stampBeforeAgain = File.GetLastWriteTimeUtc(Path.Combine(shared, "migration.json"));
        var again = DataStorage.Migrate(shared, new[] { legacyTwo, legacyOne });
        Assert.Equal(0, again.Imported);
        Assert.Equal(3, again.Total);
        Assert.Equal(sharedJournal, File.ReadAllText(Path.Combine(shared, "history", "2026-09.jsonl")));
        Assert.Equal(stampBeforeAgain, File.GetLastWriteTimeUtc(Path.Combine(shared, "migration.json")));

        oldStore.Record(TestWorkspace.Sample(Start.AddMinutes(4), 5), 60);
        var third = DataStorage.Migrate(shared, new[] { legacyOne, legacyTwo });
        Assert.Equal(1, third.Imported);
        Assert.Equal(4, third.Total);
        Assert.Equal(new[] { Start, Start.AddMinutes(1), Start.AddMinutes(2), Start.AddMinutes(4) }, new HistoryRepository(Path.Combine(shared, "history")).ReadAll().Select(x => x.Time));
        Assert.Single(Directory.GetFiles(Path.Combine(shared, "migration-backups"), "2026-09.jsonl", SearchOption.AllDirectories));
    }

    [Fact]
    public void AccountMembershipChangesAndNetChangeReasons()
    {
        var (_, samples, series) = CreateBaselineHistory("accounts");
        var missing = samples.Take(3).Select(f => HistoryFrame.From(TestWorkspace.Sample(f.Time, f.Total), 60)).ToArray();
        missing[1].Accounts[0].Login = "different-user";
        var accountSeries = HistoryMath.Series(missing, "Enterprise\ntest-user");
        Assert.Equal(2, accountSeries.Count);
        Assert.Null(accountSeries[1].Delta);
        Assert.Null(HistoryMath.Series(missing, null)[1].Delta);
        Assert.Null(HistoryMath.NetChange(HistoryMath.Series(missing, null)));

        var membership = new[]
        {
            HistoryFrame.From(TestWorkspace.Sample(Start, 10), 60),
            HistoryFrame.From(TestWorkspace.Sample(Start.AddMinutes(1), 11), 60),
            HistoryFrame.From(TestWorkspace.Sample(Start.AddMinutes(2), 12), 60)
        };
        membership[1].Accounts.Add(new HistoryAccount { Name = "Zero enterprise", Login = "test-user", Cost = 0 });
        Assert.Equal(1m, HistoryMath.Series(membership, null)[1].Delta);
        Assert.Equal(1m, HistoryMath.Series(membership, null)[2].Delta);
        Assert.Equal(2m, HistoryMath.NetChange(HistoryMath.Series(membership, null)));

        membership[1].Accounts[1].Cost = 5;
        membership[1].Total += 5;
        Assert.Null(HistoryMath.NetChange(HistoryMath.Series(membership.Take(2).ToArray(), null)));
        Assert.Null(HistoryMath.NetChange(HistoryMath.Series(membership.Skip(1).ToArray(), null)));
        Assert.Contains("非零金额", HistoryMath.NetChangeUnavailableReason(HistoryMath.Series(membership, null))!);
        Assert.Contains("记录不足", HistoryMath.NetChangeUnavailableReason(series.Take(1).ToArray())!);

        var rollover = new[]
        {
            HistoryFrame.From(TestWorkspace.Sample(new DateTimeOffset(2026, 9, 30, 23, 59, 0, TimeSpan.Zero), 999), 60),
            HistoryFrame.From(TestWorkspace.Sample(new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), 1), 60)
        };
        Assert.Contains("跨月", HistoryMath.NetChangeUnavailableReason(HistoryMath.Series(rollover, null))!);

        var reversed = new HistoryFrame
        {
            Time = Start.AddMinutes(3),
            Period = membership[1].Period,
            Total = membership[1].Total,
            Accounts = membership[1].Accounts.AsEnumerable().Reverse().ToList()
        };
        Assert.Equal(0m, HistoryMath.NetChange(HistoryMath.Series(new[] { membership[1], reversed }, null)));
    }

    [Fact]
    public void BaselineBoundariesRecordedSeriesAndSystemClock()
    {
        var (_, samples, _) = CreateBaselineHistory("baseline");
        var baselineUtcText = new DateTimeOffset(2026, 10, 20, 16, 30, 0, TimeSpan.Zero).ToString("O", CultureInfo.InvariantCulture);
        Assert.True(DateTimeOffset.TryParse(baselineUtcText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind | DateTimeStyles.AllowWhiteSpaces, out var baselineRoundTrip));
        Assert.Equal(new DateTimeOffset(2026, 10, 20, 16, 30, 0, TimeSpan.Zero), baselineRoundTrip);

        var baselineRepo = new HistoryRepository(ws.SubPath("baseline-boundaries"));
        baselineRepo.Record(TestWorkspace.Sample(new DateTimeOffset(2026, 10, 20, 0, 0, 0, TimeSpan.Zero).AddMinutes(-1), 4), 60);
        baselineRepo.Record(TestWorkspace.Sample(new DateTimeOffset(2026, 10, 20, 8, 30, 0, TimeSpan.FromHours(8)), 5), 60);
        baselineRepo.Record(TestWorkspace.Sample(new DateTimeOffset(2026, 10, 20, 9, 30, 0, TimeSpan.FromHours(8)), 6), 60);
        var baselineUtc = new DateTimeOffset(2026, 10, 20, 0, 30, 0, TimeSpan.Zero);
        var baselineSamples = baselineRepo.ReadRange(baselineUtc, new DateTimeOffset(2026, 10, 20, 2, 0, 0, TimeSpan.Zero));
        Assert.Equal(2, baselineSamples.Count);
        Assert.Equal(5m, baselineSamples[0].Total);
        Assert.Equal(6m, baselineSamples[1].Total);
        Assert.Equal(1m, HistoryMath.NetChange(HistoryMath.Series(baselineSamples, null)));
        Assert.True(SystemClock.TryParseLocalMinute("2026-10-20", "16:30", out var localBaselineUtc));
        Assert.Equal("2026-10-20 16:30", SystemClock.Local(localBaselineUtc).ToString("yyyy-MM-dd HH:mm"));
        Assert.False(SystemClock.TryParseLocalMinute("2026-02-30", "12:00", out _));
        Assert.False(SystemClock.TryParseLocalMinute("2026-10-20", "24:00", out _));

        var crossMonthBaseline = new[]
        {
            HistoryFrame.From(TestWorkspace.Sample(new DateTimeOffset(2026, 9, 30, 23, 30, 0, TimeSpan.Zero), 100), 60),
            HistoryFrame.From(TestWorkspace.Sample(new DateTimeOffset(2026, 9, 30, 23, 45, 0, TimeSpan.Zero), 110), 60),
            HistoryFrame.From(TestWorkspace.Sample(new DateTimeOffset(2026, 10, 1, 0, 15, 0, TimeSpan.Zero), 20), 60),
            HistoryFrame.From(TestWorkspace.Sample(new DateTimeOffset(2026, 10, 1, 0, 30, 0, TimeSpan.Zero), 35), 60)
        };
        Assert.Equal(25m, HistoryMath.BaselineNetChange(crossMonthBaseline, null));
        var missingMonth = crossMonthBaseline.Select(f => HistoryFrame.From(TestWorkspace.Sample(f.Time.Month == 10 ? f.Time.AddMonths(1) : f.Time, f.Total), 60)).ToArray();
        Assert.Null(HistoryMath.BaselineNetChange(missingMonth, null));
        Assert.Equal(0m, HistoryMath.BaselineNetChange(crossMonthBaseline.Take(1).ToArray(), null));
        Assert.Null(HistoryMath.BaselineNetChange(Array.Empty<HistoryFrame>(), null));

        var recordedCurve = HistoryMath.RecordedSeries(crossMonthBaseline, null);
        Assert.Equal(0m, recordedCurve[0].Value);
        Assert.Equal(25m, recordedCurve[^1].Value);
        Assert.Equal(10m, recordedCurve[2].Value);
        Assert.True(recordedCurve[2].BreakBefore);
        Assert.Equal(0.14m, HistoryMath.RecordedSeries(samples, null)[3].Value);

        var recordPreferences = new Preferences { MeasurementBaselineUtc = baselineUtcText };
        var restoredRecord = JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(recordPreferences))!;
        Assert.Equal(baselineUtcText, restoredRecord.MeasurementBaselineUtc);
        var journalBeforeDelete = File.ReadAllBytes(Path.Combine(baselineRepo.DirectoryPath, "2026-10.jsonl"));
        restoredRecord.MeasurementBaselineUtc = "";
        SettingsPolicy.Normalize(restoredRecord);
        Assert.Equal(journalBeforeDelete, File.ReadAllBytes(Path.Combine(baselineRepo.DirectoryPath, "2026-10.jsonl")));
        Assert.Equal(3, new HistoryRepository(baselineRepo.DirectoryPath).ReadAll().Count);
        Assert.Equal(2, new HistoryRepository(baselineRepo.DirectoryPath).ReadRange(baselineUtc, baselineUtc.AddHours(2)).Count);

        Assert.Equal(1m, HistoryMath.BaselineNetChange(new[]
        {
            HistoryFrame.From(TestWorkspace.Sample(new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), 1), 60),
            HistoryFrame.From(TestWorkspace.Sample(new DateTimeOffset(2026, 10, 1, 2, 0, 0, TimeSpan.Zero), 2), 60)
        }, null));
    }

    [Fact]
    public void HistoryRangesTodayDstAndUtcQuotaMonthBoundaries()
    {
        var china = TimeZoneInfo.CreateCustomTimeZone("Test UTC+8", TimeSpan.FromHours(8), "Test UTC+8", "Test UTC+8");
        var todayNow = new DateTimeOffset(2026, 10, 8, 14, 30, 0, TimeSpan.FromHours(8));
        var midnight = new DateTimeOffset(2026, 10, 8, 0, 0, 0, TimeSpan.FromHours(8));
        Assert.Equal("today", HistoryRanges.Normalize("today"));
        Assert.Equal("今天", HistoryRanges.Label("today"));
        Assert.Equal(midnight, HistoryRanges.Start("today", todayNow, china));
        Assert.Equal(midnight, HistoryRanges.Start("today", todayNow.ToUniversalTime(), china));
        Assert.Equal(midnight.AddDays(1), HistoryRanges.Start("today", midnight.AddDays(1), china));
        Assert.Equal(midnight, HistoryRanges.Start("today", midnight, china));
        Assert.Equal(todayNow.AddHours(-24), HistoryRanges.Start("24h", todayNow));
        Assert.Equal(todayNow.AddDays(-7), HistoryRanges.Start("7d", todayNow));
        Assert.Equal("month", HistoryRanges.Normalize("all"));
        Assert.Equal("month", HistoryRanges.Normalize("2026-13"));

        var todayPreferences = JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(new Preferences { HistoryRange = "today" }))!;
        Assert.Equal("today", HistoryRanges.Normalize(todayPreferences.HistoryRange));

        var eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
        var springMidnight = HistoryRanges.Start("today", new DateTimeOffset(2026, 3, 8, 12, 0, 0, TimeSpan.FromHours(-4)), eastern);
        Assert.Equal(new DateTimeOffset(2026, 3, 8, 0, 0, 0, TimeSpan.FromHours(-5)), springMidnight);
        Assert.Equal(TimeSpan.FromHours(-5), springMidnight.Offset);
        var fallMidnight = HistoryRanges.Start("today", new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.FromHours(-5)), eastern);
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.FromHours(-4)), fallMidnight);
        Assert.Equal(TimeSpan.FromHours(-4), fallMidnight.Offset);

        var todayRepository = new HistoryRepository(ws.SubPath("today-boundaries"));
        todayRepository.Record(TestWorkspace.Sample(midnight.AddSeconds(-1), 1), 60);
        todayRepository.Record(TestWorkspace.Sample(midnight.ToUniversalTime(), 2), 60);
        todayRepository.Record(TestWorkspace.Sample(todayNow, 3), 60);
        todayRepository.Record(TestWorkspace.Sample(todayNow.AddSeconds(1), 4), 60);
        var todaySamples = todayRepository.ReadRange(HistoryRanges.Start("today", todayNow, china), todayNow);
        Assert.Equal(2, todaySamples.Count);
        Assert.Equal(2m, todaySamples[0].Total);
        Assert.Equal(3m, todaySamples[1].Total);
        Assert.Null(HistoryMath.Series(todaySamples.TakeLast(1).ToList(), null)[0].Delta);

        var beforeReset = new DateTimeOffset(2026, 10, 1, 7, 59, 59, TimeSpan.FromHours(8));
        var reset = beforeReset.AddSeconds(1);
        Assert.Equal("2026-09", HistoryRanges.Period(beforeReset));
        Assert.Equal("2026-10", HistoryRanges.Period(reset));
        Assert.Equal(reset, HistoryRanges.Start("month", reset));
        Assert.Equal(new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero), HistoryRanges.Start("month", beforeReset));
        Assert.Equal(new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero), HistoryRanges.Start("2026-09", todayNow));
        Assert.Equal(reset.AddTicks(-1), HistoryRanges.End("2026-09", todayNow));
        Assert.Equal(todayNow, HistoryRanges.End("2026-10", todayNow));

        var legacyBoundary = new[] { HistoryFrame.From(TestWorkspace.Sample(beforeReset, 900), 60), HistoryFrame.From(TestWorkspace.Sample(reset, 0.1m), 60) };
        foreach (var f in legacyBoundary) f.Period = "2026-10";
        Assert.Null(HistoryMath.Series(legacyBoundary, null)[1].Delta);

        var localBoundary = new[] { HistoryFrame.From(TestWorkspace.Sample(beforeReset.AddHours(-8), 890), 60), HistoryFrame.From(TestWorkspace.Sample(beforeReset, 900), 60) };
        localBoundary[0].Period = "2026-09";
        localBoundary[1].Period = "2026-10";
        Assert.Equal(10m, HistoryMath.NetChange(HistoryMath.Series(localBoundary, null)));
        Assert.Equal("2026-09", HistoryFrame.From(TestWorkspace.Sample(beforeReset, 1), 60).Period);
    }
}
