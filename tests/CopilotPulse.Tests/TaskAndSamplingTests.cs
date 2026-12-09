using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Xunit;

namespace CopilotPulse.Tests;

public sealed class TaskAndSamplingTests : IDisposable
{
    private readonly TestWorkspace ws = new();
    private static readonly DateTimeOffset Now = new(2026, 10, 21, 12, 0, 0, TimeSpan.FromHours(8));

    public void Dispose() => ws.Dispose();

    private static HistoryFrame Frame(int seconds, decimal amount) => HistoryFrame.From(new Consumption
    {
        Ok = true,
        FetchedAt = Now.AddSeconds(seconds),
        Total = amount,
        Accounts = new() { new Account { Name = "Private Enterprise", Login = "secret-corp-account", Cost = amount } }
    }, 60);

    [Fact]
    public void TaskLifecycleValidationRollbackAndFileContention()
    {
        string path = ws.SubPath("tasks.json");
        var tasks = new TaskRepository(path);
        var first = tasks.Start("Fix login bug", Now, 15);
        Assert.Equal(TimeSpan.Zero, first.StartUtc.Offset);
        Assert.Equal(15, first.Cadence);
        Assert.Throws<InvalidOperationException>(() => tasks.Start("second", Now, 60));

        tasks.Rename(first.Id, "Customer proposal");
        var reloadedActive = Assert.Single(new TaskRepository(path).Tasks);
        Assert.Equal("Customer proposal", reloadedActive.Name);
        Assert.Null(reloadedActive.EndUtc);

        tasks.End(first.Id, Now.AddMinutes(4));
        Assert.Equal(Now.AddMinutes(4), new TaskRepository(path).Tasks.Single().EndUtc);

        tasks.Start("Code review", Now.AddMinutes(5), 60);
        Assert.Equal(2, new TaskRepository(path).Tasks.Count);

        tasks.SyncBaseline("", 60, Now.AddMinutes(6));
        Assert.All(new TaskRepository(path).Tasks, t => Assert.NotNull(t.EndUtc));

        tasks.SyncBaseline(Now.AddMinutes(8).ToString("O"), 60, Now.AddMinutes(9));
        Assert.Equal(Now.AddMinutes(8), tasks.Tasks.Last().StartUtc);
        tasks.SyncBaseline(Now.AddMinutes(8).ToString("O"), 60, Now.AddMinutes(10));
        Assert.Equal(3, tasks.Tasks.Count);

        Assert.Equal("AB", TaskRepository.CleanName("  A\r\nB\t "));
        Assert.Equal(100, TaskRepository.CleanName(new string('x', 500)).Length);

        string corrupt = ws.SubPath("corrupt-tasks.json");
        File.WriteAllText(corrupt, "[null]");
        Assert.Throws<InvalidDataException>(() => _ = new TaskRepository(corrupt));
        Assert.Equal("[null]", File.ReadAllText(corrupt));

        string locked = ws.SubPath("locked-tasks.json");
        var blocked = new TaskRepository(locked);
        Directory.CreateDirectory(locked);
        Assert.ThrowsAny<Exception>(() => blocked.Start("Should not persist", Now, 60));
        Assert.Empty(blocked.Tasks);

        if (OperatingSystem.IsWindows())
        {
            string contendedPath = ws.SubPath("contended-tasks.json");
            var contended = new TaskRepository(contendedPath);
            var saved = contended.Start("Before", Now, 60);
            using (var held = new FileStream(contendedPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var release = new Thread(() => { Thread.Sleep(70); held.Dispose(); });
                release.Start();
                try { contended.Rename(saved.Id, "After"); }
                finally { release.Join(); }
            }
            Assert.Equal("After", new TaskRepository(contendedPath).Tasks.Single().Name);
            byte[] prior = File.ReadAllBytes(contendedPath);
            using (var held = new FileStream(contendedPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.ThrowsAny<Exception>(() => contended.Rename(saved.Id, "Must not persist"));
                Assert.Equal("After", contended.Tasks.Single().Name);
                Assert.Equal(prior, File.ReadAllBytes(contendedPath));
            }
        }

        string skewPath = ws.SubPath("clock-skew-tasks.json");
        var skewRepo = new TaskRepository(skewPath);
        var skewed = skewRepo.Start("Clock rollback manual end", Now, 60);
        var lateMarker = Now.AddMinutes(5);
        skewRepo.AddMarker(skewed.Id, "Before NTP step back", lateMarker);
        skewRepo.End(skewed.Id, Now.AddMinutes(3));
        Assert.Equal(lateMarker.ToUniversalTime(), new TaskRepository(skewPath).Tasks.Single().EndUtc);

        string settleSkewPath = ws.SubPath("clock-skew-settlement.json");
        var settleSkewRepo = new TaskRepository(settleSkewPath);
        var settleTask = settleSkewRepo.Start("Clock rollback settlement", Now, 60);
        var settleMarker = Now.AddMinutes(12);
        settleSkewRepo.AddMarker(settleTask.Id, "Late marker", settleMarker);
        settleSkewRepo.RequestSettlement(settleTask.Id, Now.AddMinutes(1));
        Assert.True(settleSkewRepo.AdvanceSettlement(Now.AddMinutes(11)));
        Assert.Equal(settleMarker.ToUniversalTime(), new TaskRepository(settleSkewPath).Tasks.Single().EndUtc);

        var demoTasks = new TaskRepository(null);
        demoTasks.Start("Demo", Now, 60);
        Assert.Equal(3, new TaskRepository(path).Tasks.Count);
    }

    [Fact]
    public void SamplingHealthMeasureStatesAndExports()
    {
        var frames = new[] { Frame(-60, 90), Frame(0, 100), Frame(60, 101), Frame(240, 107), Frame(300, 109) };
        var task = new MeasurementTask { Name = "Private task name", StartUtc = Now, EndUtc = Now.AddMinutes(4), Cadence = 60 };
        var events = new[]
        {
            new SamplingEvent(Now.AddSeconds(-1), "network", 60),
            new SamplingEvent(Now.AddSeconds(90), "network", 60),
            new SamplingEvent(Now.AddSeconds(100), "syncing", 60),
            new SamplingEvent(Now.AddSeconds(110), "syncing", 60),
            new SamplingEvent(Now.AddSeconds(240), "live", 60),
            new SamplingEvent(Now.AddSeconds(241), "network", 60)
        };

        var metrics = SamplingHealth.Measure(task, frames, events, Now.AddMinutes(20));
        Assert.Equal(3, metrics.Samples);
        Assert.Equal(7m, metrics.Delta);
        Assert.Single(metrics.Gaps);
        Assert.Equal(2, metrics.Gaps[0].EstimatedMissing);
        Assert.Equal(1, metrics.FailedAttempts);
        Assert.Equal(1, metrics.RetryAttempts);
        Assert.Equal(Now.AddMinutes(4), metrics.LastSuccess);
        Assert.Equal(metrics.Delta, SamplingHealth.Measure(task, frames, events, Now.AddDays(1)).Delta);

        var none = SamplingHealth.Measure(task, Array.Empty<HistoryFrame>(), events, Now);
        Assert.Null(none.Delta);
        Assert.Equal(0, none.Samples);
        Assert.Single(none.Gaps);

        var flat = new[] { Frame(0, 100), Frame(60, 100) };
        Assert.Equal(2, SamplingHealth.Measure(task, flat, events, Now).Samples);
        Assert.Equal("fresh", SamplingHealth.State("live", false, Now.AddSeconds(-30), Now, 60));
        Assert.Equal("delayed", SamplingHealth.State("live", false, Now.AddMinutes(-5), Now, 60));
        Assert.Equal("delayed", SamplingHealth.State("network", false, Now, Now, 60));
        Assert.Equal("page", SamplingHealth.State("login", false, Now, Now, 60));
        Assert.Equal("sampling", SamplingHealth.State("syncing", false, Now, Now, 60));
        Assert.Equal("paused", SamplingHealth.State("syncing", true, Now, Now, 60));

        var early = SamplingHealth.Measure(task, new[] { Frame(180, 104) }, events, Now);
        Assert.Equal(Now, early.Gaps[0].From);
        Assert.Equal(2, early.Gaps[0].EstimatedMissing);

        var trailing = SamplingHealth.Measure(task, new[] { Frame(0, 100) }, events, Now);
        Assert.Equal(task.EndUtc, trailing.Gaps[0].Until);

        var offsetTask = new MeasurementTask { StartUtc = Now.ToOffset(TimeSpan.FromHours(-7)), EndUtc = Now.AddMinutes(4).ToOffset(TimeSpan.FromHours(-7)), Cadence = 60 };
        Assert.Equal(metrics.Delta, SamplingHealth.Measure(offsetTask, frames, events, Now).Delta);

        string journalDir = ws.SubPath("sampling");
        var journal = new SamplingRepository(journalDir);
        journal.Append(events[1]);
        journal.Append(events[2]);
        Assert.Equal(2, new SamplingRepository(journalDir).ReadAll().Count);
        string journalFile = Directory.GetFiles(journalDir).Single();
        File.AppendAllText(journalFile, "{partial");
        journal.Append(events[4]);
        Assert.Equal(3, new SamplingRepository(journalDir).ReadAll().Count);

        var multiMonthDir = ws.SubPath("sampling-multi");
        var multiMonthJournal = new SamplingRepository(multiMonthDir);
        var sepEvent = new SamplingEvent(new DateTimeOffset(2026, 9, 30, 23, 59, 0, TimeSpan.Zero), "live", 60);
        var octStartEvent = new SamplingEvent(new DateTimeOffset(2026, 10, 1, 0, 1, 0, TimeSpan.Zero), "syncing", 60);
        var octEndEvent = new SamplingEvent(new DateTimeOffset(2026, 10, 31, 23, 59, 0, TimeSpan.Zero), "live", 60);
        var novEvent = new SamplingEvent(new DateTimeOffset(2026, 11, 1, 0, 5, 0, TimeSpan.Zero), "network", 60);
        multiMonthJournal.Append(sepEvent);
        multiMonthJournal.Append(octStartEvent);
        multiMonthJournal.Append(octEndEvent);
        multiMonthJournal.Append(novEvent);

        var octRange = multiMonthJournal.ReadRange(new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 10, 31, 23, 59, 59, TimeSpan.Zero));
        Assert.Equal(new[] { octStartEvent, octEndEvent }, octRange);
        Assert.Equal(multiMonthJournal.ReadAll(), multiMonthJournal.ReadRange(DateTimeOffset.MinValue, DateTimeOffset.MaxValue));

        var sliceFrames = new[] { Frame(-60, 90), Frame(0, 100), Frame(60, 101), Frame(240, 107), Frame(300, 109) };
        var sliced = SamplingHealth.SliceSorted(sliceFrames, f => f.Time, Now, Now.AddMinutes(4));
        Assert.Equal(3, sliced.Count);
        Assert.Equal(Now, sliced[0].Time);
        Assert.Equal(Now.AddMinutes(4), sliced[^1].Time);
        Assert.Empty(SamplingHealth.SliceSorted(sliceFrames, f => f.Time, Now.AddDays(1), Now.AddDays(2)));
        Assert.Empty(SamplingHealth.SliceSorted(sliceFrames, f => f.Time, Now.AddMinutes(5), Now));

        string anonymous = TaskExport.Json(new[] { task }, frames, events, Now, true);
        Assert.DoesNotContain("secret-corp-account", anonymous);
        Assert.DoesNotContain("Private task name", anonymous);
        Assert.DoesNotContain("Private Enterprise", anonymous);
        Assert.Equal(5, JsonDocument.Parse(anonymous).RootElement.GetProperty("samples").GetArrayLength());

        string named = TaskExport.Json(new[] { task }, frames, events, Now, false);
        Assert.Contains("secret-corp-account", named);
        Assert.Contains("Private task name", named);

        task.Name = "=HYPERLINK(\"bad\")";
        string csv = TaskExport.Csv(new[] { task }, frames, events, Now, false);
        Assert.DoesNotContain("' =", csv);
        Assert.Contains("'=HYPERLINK(\"\"bad\"\")", csv);
        Assert.DoesNotContain("secret-corp-account", csv);

        string anonCsv = TaskExport.Csv(new[] { task }, frames, events, Now, true);
        Assert.DoesNotContain("HYPERLINK", anonCsv);
        Assert.Contains("Task 1", anonCsv);

        string summary = TaskExport.Summary(task, metrics);
        Assert.Contains("7.00", summary);
        Assert.Contains("3 valid samples", summary);
    }
}
