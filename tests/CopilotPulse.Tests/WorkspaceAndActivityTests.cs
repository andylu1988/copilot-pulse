using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace CopilotPulse.Tests;

public sealed class WorkspaceAndActivityTests : IDisposable
{
    private readonly TestWorkspace ws = new();
    private static readonly DateTimeOffset Now = new(2026, 10, 21, 12, 0, 0, TimeSpan.Zero);

    public void Dispose() => ws.Dispose();

    private static HistoryFrame Frame(DateTimeOffset time, decimal value) => HistoryFrame.From(new Consumption
    {
        Ok = true,
        FetchedAt = time,
        Total = value,
        Accounts = new() { new Account { Name = "Example", Login = "demo", Cost = value } }
    }, 60);

    [Fact]
    public void SettlementMarkersActivitySummaryAndExportsV2()
    {
        string path = ws.SubPath("workspace-tasks.json");
        var repo = new TaskRepository(path);
        var task = repo.Start("Task A", Now, 60);
        repo.AddMarker(task.Id, "Run tests", Now.AddMinutes(1));
        repo.RequestSettlement(task.Id, Now.AddMinutes(2));

        repo = new TaskRepository(path);
        Assert.Equal(Now.AddMinutes(2), repo.Tasks[0].SettlementRequestedUtc);
        Assert.Equal("Run tests", repo.Tasks[0].Markers.Single().Name);

        repo.RequestSettlement(task.Id, Now.AddMinutes(3));
        Assert.Equal(Now.AddMinutes(2), repo.Tasks[0].SettlementRequestedUtc);
        Assert.False(repo.AdvanceSettlement(Now.AddMinutes(3), Now.AddMinutes(1)));
        Assert.Equal(0, repo.Tasks[0].SettlementSamples);

        Assert.False(repo.AdvanceSettlement(Now.AddMinutes(3), Now.AddMinutes(3)));
        Assert.Equal(1, repo.Tasks[0].SettlementSamples);

        repo.AdvanceSettlement(Now.AddMinutes(4), Now.AddMinutes(3));
        repo.AdvanceSettlement(Now.AddMinutes(4), Now.AddMinutes(5));
        Assert.Equal(1, repo.Tasks[0].SettlementSamples);

        repo.Rename(task.Id, "Renamed");
        Assert.Equal(1, repo.Tasks[0].SettlementSamples);
        Assert.Single(repo.Tasks[0].Markers);

        repo.AdvanceSettlement(Now.AddMinutes(4), Now.AddMinutes(4));
        Assert.True(repo.AdvanceSettlement(Now.AddMinutes(5), Now.AddMinutes(5)));
        Assert.Equal("observed", repo.Tasks[0].SettlementResult);
        Assert.Equal(Now.AddMinutes(5), repo.Tasks[0].EndUtc);
        Assert.Equal(3, new TaskRepository(path).Tasks[0].SettlementSamples);

        task = repo.Start("Timeout", Now.AddHours(1), 60);
        repo.RequestSettlement(task.Id, Now.AddHours(1));
        Assert.False(repo.AdvanceSettlement(Now.AddHours(1).AddMinutes(9)));
        Assert.True(repo.AdvanceSettlement(Now.AddHours(1).AddMinutes(10)));
        Assert.Equal("timeout", repo.Tasks.Last().SettlementResult);

        task = repo.Start("Manual", Now.AddHours(2), 60);
        repo.AddMarker(task.Id, "Stage", Now.AddHours(2));
        repo.RequestSettlement(task.Id, Now.AddHours(2));
        repo.End(task.Id, Now.AddHours(2).AddMinutes(1));
        Assert.Equal("manual", repo.Tasks.Last().SettlementResult);
        Assert.Single(repo.Tasks.Last().Markers);
        Assert.Throws<InvalidOperationException>(() => repo.AddMarker(task.Id, "late", Now.AddHours(3)));

        var frames = new[] { Frame(Now, 100), Frame(Now.AddMinutes(1), 105), Frame(Now.AddMinutes(2), 105), Frame(Now.AddMinutes(3), 103), Frame(Now.AddHours(1), 110) };
        var daily = ActivitySummary.Days(frames, Now.Date, Now.Date.AddDays(1), TimeZoneInfo.Utc);
        Assert.Equal(5m, daily[0].Delta);
        Assert.Null(daily[1].Delta);
        Assert.Equal(0, daily[1].Samples);
        Assert.Equal(120, daily[0].CoveredSeconds);

        Assert.Equal(0m, ActivitySummary.Days(new[] { Frame(Now, 10), Frame(Now.AddMinutes(1), 10) }, Now.Date, Now.Date, TimeZoneInfo.Utc)[0].Delta);
        Assert.Null(ActivitySummary.Days(new[] { Frame(Now, 10) }, Now.Date, Now.Date, TimeZoneInfo.Utc)[0].Delta);

        var boundary = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        var reset = new[] { Frame(boundary.AddMinutes(-1), 100), Frame(boundary, 1), Frame(boundary.AddMinutes(1), 3) };
        var china = TimeZoneInfo.CreateCustomTimeZone("Test+8", TimeSpan.FromHours(8), "Test+8", "Test+8");
        var west = TimeZoneInfo.CreateCustomTimeZone("Test-7", TimeSpan.FromHours(-7), "Test-7", "Test-7");
        Assert.Equal(2m, ActivitySummary.Days(reset, boundary.Date, boundary.Date, china)[0].Delta);
        Assert.Equal(3, ActivitySummary.Days(reset, boundary.Date.AddDays(-1), boundary.Date, west)[0].Samples);

        var month = ActivitySummary.Month("2026-10", frames, repo.Tasks, china);
        Assert.Equal(110m, month.LastObserved);
        Assert.Equal(Now.AddHours(1), month.LastSampleUtc);
        Assert.True(Math.Abs(month.CoveragePercent - 120d / (31 * 86400) * 100) < 0.000001);
        Assert.Equal(3, month.SavedTasks);
        Assert.Equal(new DateTime(2026, 10, 1), month.Days.First().Date);
        Assert.Equal(new DateTime(2026, 11, 1), month.Days.Last().Date);

        var empty = ActivitySummary.Month("2026-09", frames, repo.Tasks, china);
        Assert.Null(empty.LastObserved);
        Assert.Null(empty.MostActiveDate);
        Assert.Equal(0d, empty.CoveragePercent);

        var events = new[] { new SamplingEvent(Now, "live", 60) };
        string csv = TaskExport.Csv(repo.Tasks, frames, events, Now.AddDays(1), true);
        Assert.Contains("settlement_result", csv);
        Assert.Contains("\"marker\"", csv);
        Assert.DoesNotContain("Run tests", csv);
        Assert.DoesNotContain("Renamed", csv);
        Assert.DoesNotContain("Stage", csv);
        Assert.All(csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries), row => Assert.Equal(17, row.Split(',').Length));

        string json = TaskExport.Json(repo.Tasks, frames, events, Now.AddDays(1), true);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(2, doc.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Contains("observed", json);
        Assert.Contains("Marker", json);
        Assert.DoesNotContain("Run tests", json);
        Assert.DoesNotContain("Renamed", json);

        Assert.Equal(0d, ActivitySummary.HeatStrength(null, 100));
        Assert.Equal(0d, ActivitySummary.HeatStrength(0m, 100));
        Assert.Equal(0d, ActivitySummary.HeatStrength(-5m, 100));
        Assert.True(Math.Abs(ActivitySummary.HeatStrength(100m, 100) - 0.76) < 0.0001);
        double lowStrength = ActivitySummary.HeatStrength(1m, 100);
        Assert.InRange(lowStrength, 0.14001, 0.75999);
    }

    [Fact]
    public void MonthlyArchiveServiceGeneratesOnlyStalePastMonthsAtomically()
    {
        var historyDir = ws.SubPath("history");
        var archivesDir = ws.SubPath("archives");
        var tasksPath = ws.SubPath("tasks.json");

        var history = new HistoryRepository(historyDir);
        var tasks = new TaskRepository(tasksPath);

        history.Record(TestWorkspace.Sample(new DateTimeOffset(2026, 9, 10, 8, 0, 0, TimeSpan.Zero), 12), 60);
        history.Record(TestWorkspace.Sample(new DateTimeOffset(2026, 10, 5, 8, 0, 0, TimeSpan.Zero), 25), 60);
        history.Record(TestWorkspace.Sample(new DateTimeOffset(2026, 11, 3, 8, 0, 0, TimeSpan.Zero), 40), 60);

        var novNow = new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero);
        DateTime baseUtc = DateTime.UtcNow.AddMinutes(-30);
        foreach (string f in Directory.GetFiles(historyDir, "*.jsonl"))
            File.SetLastWriteTimeUtc(f, baseUtc);

        int firstWriteCount = MonthlyArchiveService.RefreshStaleArchives(history, archivesDir, tasksPath, tasks.Tasks, TimeZoneInfo.Utc, novNow);
        Assert.Equal(2, firstWriteCount);
        Assert.True(File.Exists(Path.Combine(archivesDir, "2026-09.json")));
        Assert.True(File.Exists(Path.Combine(archivesDir, "2026-10.json")));
        Assert.False(File.Exists(Path.Combine(archivesDir, "2026-11.json")));
        Assert.Empty(Directory.GetFiles(archivesDir, "*.tmp"));

        int secondWriteCount = MonthlyArchiveService.RefreshStaleArchives(history, archivesDir, tasksPath, tasks.Tasks, TimeZoneInfo.Utc, novNow);
        Assert.Equal(0, secondWriteCount);

        File.SetLastWriteTimeUtc(Path.Combine(historyDir, "2026-09.jsonl"), DateTime.UtcNow.AddMinutes(5));
        int rebuiltJournalCount = MonthlyArchiveService.RefreshStaleArchives(history, archivesDir, tasksPath, tasks.Tasks, TimeZoneInfo.Utc, novNow);
        Assert.Equal(1, rebuiltJournalCount);

        File.WriteAllText(tasksPath, "[]");
        File.SetLastWriteTimeUtc(tasksPath, DateTime.UtcNow.AddMinutes(10));
        int rebuiltTasksCount = MonthlyArchiveService.RefreshStaleArchives(history, archivesDir, tasksPath, tasks.Tasks, TimeZoneInfo.Utc, novNow);
        Assert.Equal(2, rebuiltTasksCount);
        Assert.Empty(Directory.GetFiles(archivesDir, "*.tmp"));
    }
}
