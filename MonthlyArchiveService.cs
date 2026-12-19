using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace CopilotPulse;

public static class MonthlyArchiveService
{
    public static int RefreshStaleArchives(
        HistoryRepository history,
        string archivesDirectory,
        string? tasksFilePath,
        IReadOnlyList<MeasurementTask> tasks,
        TimeZoneInfo zone,
        DateTimeOffset nowUtc)
    {
        string current = HistoryRanges.Period(nowUtc);
        var pastMonths = history.AvailableMonths().Where(m => string.CompareOrdinal(m, current) < 0).ToArray();
        if (pastMonths.Length == 0) return 0;

        DateTime tasksWriteUtc = !string.IsNullOrWhiteSpace(tasksFilePath) && File.Exists(tasksFilePath)
            ? File.GetLastWriteTimeUtc(tasksFilePath)
            : DateTime.MinValue;

        Directory.CreateDirectory(archivesDirectory);
        int written = 0;

        foreach (string month in pastMonths)
        {
            string path = Path.Combine(archivesDirectory, month + ".json");
            string journalPath = Path.Combine(history.DirectoryPath, month + ".jsonl");
            DateTime sourceWriteUtc = File.Exists(journalPath) ? File.GetLastWriteTimeUtc(journalPath) : DateTime.MinValue;
            if (tasksWriteUtc > sourceWriteUtc) sourceWriteUtc = tasksWriteUtc;
            if (File.Exists(path) && File.GetLastWriteTimeUtc(path) >= sourceWriteUtc) continue;

            var start = HistoryRanges.Start(month, nowUtc);
            var end = start.AddMonths(1).AddTicks(-1);
            var monthFrames = history.ReadRange(start, end);
            string json = JsonSerializer.Serialize(ActivitySummary.Month(month, monthFrames, tasks, zone), Store.Json);

            string? temp = null;
            try
            {
                temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(temp, json);
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        File.Move(temp, path, true);
                        break;
                    }
                    catch (Exception ex) when (attempt < 3 && ex is UnauthorizedAccessException or IOException)
                    {
                        System.Threading.Thread.Sleep(25 * (attempt + 1));
                    }
                }
                temp = null;
                written++;
            }
            finally
            {
                if (temp != null)
                {
                    try { if (File.Exists(temp)) File.Delete(temp); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        return written;
    }
}
