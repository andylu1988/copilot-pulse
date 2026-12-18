using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CopilotPulse;

public partial class MainWindow
{
    private HistoryRepository? history;
    private HistoryWindow? historyWindow;
    private HistoryWindow? recordingWindow;
    private IReadOnlyList<HistoryFrame>? demoHistory;
    private int miniRevision;
    private DateTimeOffset miniHistoryUpdated;
    private IReadOnlyList<HistoryPoint> islandHistoryPoints = Array.Empty<HistoryPoint>();
    private DateTimeOffset? islandHistoryFrom, islandHistoryUntil;
    private string islandHistoryNetText = "";
    private decimal? miniBaselineDelta, miniTrendDelta, miniTodayDelta, mini7dDelta, miniSecondaryDelta, recentBurnRatePerHour, recentSpikeDelta;
    private int? todayPeakHour;
    private string? idleTaskRemindedId;
    private bool ShowMiniHistoryDelta => !ShowMiniTaskDelta && !string.IsNullOrEmpty(preferences.MiniHistoryRange);
    private string MiniMetricCaption => ShowMiniTaskDelta ? UiText.T("任务增量", "TASK DELTA") : ShowMiniHistoryDelta ? UiText.Range(preferences.MiniHistoryRange) + UiText.T("增量", " DELTA") : UiText.T("本月累计", "MONTH TO DATE");
    private bool HasActiveMeasurement => DateTimeOffset.TryParse(preferences.MeasurementBaselineUtc, out _);
    private bool ShowMiniTaskDelta => preferences.MiniShowRecordDelta && HasActiveMeasurement;

    private static int? ComputeTodayPeakHour(HistoryFrame[] todayFrames)
    {
        if (todayFrames.Length < 2) return null;
        var ordered = todayFrames.OrderBy(f => f.Time).ToArray();
        var buckets = new decimal[24];
        for (int i = 1; i < ordered.Length; i++)
        {
            var a = ordered[i - 1];
            var b = ordered[i];
            if (a.Period != b.Period) continue;
            var delta = HistoryMath.BaselineNetChange(new[] { a, b }, null);
            if (delta.HasValue && delta.Value > 0)
                buckets[b.Time.ToLocalTime().Hour] += delta.Value;
        }
        int? best = null;
        decimal bestVal = 0m;
        for (int h = 0; h < 24; h++)
        {
            if (buckets[h] > bestVal) { bestVal = buckets[h]; best = h; }
        }
        return best;
    }

    private void InitializeHistory()
    {
        if (App.Demo) { demoHistory = CreateDemoHistory(); InitializeTasks(); _ = RefreshMiniHistoryAsync(); return; }
        if (App.Smoke) return;
        history = new HistoryRepository(Path.Combine(App.DataDirectory, "history"));
        history.Changed += HistoryChanged;
        InitializeTasks();
        _ = RefreshMiniHistoryAsync();
    }

    private void RecordHistory(Consumption value)
    {
        if (history == null) return;
        history.Record(value, preferences.RefreshSeconds);
        if (history.LastError != null) HistorySummary.Text = history.LastError;
    }

    private async void HistoryChanged() => await RefreshMiniHistoryAsync();
    private async Task RefreshMiniHistoryAsync()
    {
        int request = ++miniRevision;
        try
        {
            DateTimeOffset now = DateTimeOffset.Now;
            DateTimeOffset start = HistoryRanges.Start(preferences.HistoryRange, now);
            DateTimeOffset end = HistoryRanges.End(preferences.HistoryRange, now);
            var frames = demoHistory != null ? demoHistory.Where(f => f.Time >= start && f.Time <= end).ToList() : (history == null ? Array.Empty<HistoryFrame>() : await Task.Run(() => history.ReadRange(start, end)));
            bool hasBaseline = DateTimeOffset.TryParse(preferences.MeasurementBaselineUtc, out var baseline);
            var baselineFrames = !hasBaseline ? Array.Empty<HistoryFrame>() : demoHistory != null ? demoHistory.Where(f => f.Time >= baseline && f.Time <= now).ToArray() : history == null ? Array.Empty<HistoryFrame>() : (await Task.Run(() => history.ReadRange(baseline, now))).ToArray();
            string miniRange = string.IsNullOrEmpty(preferences.MiniHistoryRange) ? "today" : HistoryRanges.Normalize(preferences.MiniHistoryRange);
            var miniStart = HistoryRanges.Start(miniRange, now); var miniEnd = HistoryRanges.End(miniRange, now);
            var todayStart = HistoryRanges.Start("today", now);
            string secondaryRange = EffectiveMiniSecondaryMetric;
            if (secondaryRange is "total" or "task" or "rate" or "model") secondaryRange = "today";
            var secondaryStart = HistoryRanges.Start(secondaryRange, now); var secondaryEnd = HistoryRanges.End(secondaryRange, now);
            var spikeStart = now.AddMinutes(-Math.Max(60, preferences.SpikeWindowMinutes));
            bool need7d = preferences.DisplayMode == "island" && (preferences.IslandPrimaryMetric == "7d" || preferences.IslandSlot2 == "7d");
            var weekStart = need7d ? HistoryRanges.Start("7d", now) : todayStart;
            var sharedStart = new[] { miniStart, todayStart, secondaryStart, spikeStart, weekStart }.Min();
            var sharedEnd = new[] { miniEnd, now, secondaryEnd }.Max();
            var sharedFrames = demoHistory ?? (history == null ? Array.Empty<HistoryFrame>() : await Task.Run(() => history.ReadRange(sharedStart, sharedEnd)));
            var miniFrames = sharedFrames.Where(f => f.Time >= miniStart && f.Time <= miniEnd).ToArray();
            var todayFrames = sharedFrames.Where(f => f.Time >= todayStart && f.Time <= now).ToArray();
            if (closing || request != miniRevision) return;
            miniSecondaryDelta = HistoryMath.BaselineNetChange(sharedFrames.Where(f => f.Time >= secondaryStart && f.Time <= secondaryEnd).ToArray(), null);
            miniTrendDelta = HistoryMath.BaselineNetChange(miniFrames, null);
            miniTodayDelta = HistoryMath.BaselineNetChange(todayFrames, null);
            mini7dDelta = need7d ? HistoryMath.BaselineNetChange(sharedFrames.Where(f => f.Time >= weekStart && f.Time <= now).ToArray(), null) : null;
            recentBurnRatePerHour = UsageInsights.RecentTotalRate(sharedFrames, TimeSpan.FromHours(1), now)?.PerHour;
            recentSpikeDelta = preferences.SpikeAlertEnabled ? UsageInsights.RecentSpikeDelta(sharedFrames, preferences.SpikeWindowMinutes, now) : null;
            todayPeakHour = ComputeTodayPeakHour(todayFrames);
            BaselinePanel.Visibility = hasBaseline ? Visibility.Visible : Visibility.Collapsed;
            RecordPointButton.Content = hasBaseline ? UiText.T("结束并保存计量", "End & save measurement") : UiText.T("开始任务计量", "Start measurement");
            RefreshMiniRecordDeltaButton();
            var activeTask = measurementTasks?.Tasks.SingleOrDefault(t => t.EndUtc == null);
            if (activeTask == null) idleTaskRemindedId = null;
            else if (preferences.IdleTaskReminder && activeTask.SettlementRequestedUtc == null && (now - activeTask.StartUtc) >= TimeSpan.FromHours(3))
            {
                var lastHourFrames = sharedFrames.Where(f => f.Time >= now.AddHours(-1) && f.Time <= now).ToArray();
                if (lastHourFrames.Length >= 2 && (HistoryMath.BaselineNetChange(lastHourFrames, null) ?? 0m) <= 0m && idleTaskRemindedId != activeTask.Id)
                {
                    idleTaskRemindedId = activeTask.Id;
                    ShowDesktopStatus(UiText.T($"任务「{UiText.TaskName(activeTask.Name)}」已空闲 1 小时，可右键或展开面板结束结算", $"Task \"{UiText.TaskName(activeTask.Name)}\" has been idle for 1h — ready to finish?"));
                }
            }
            if (activeTask?.SettlementRequestedUtc != null) RecordPointButton.Content = UiText.T("等待结算 · 立即结束", "Settling · Finish now");
            BaselineTitle.Text = activeTask != null ? UiText.TaskName(activeTask.Name) : UiText.T("任务计量增量  ↗", "Task measurement delta  ↗");
            BaselineTitle.ToolTip = BaselineTitle.Text;
            var baselinePoints = HistoryMath.Series(baselineFrames, null);
            miniBaselineDelta = HistoryMath.BaselineNetChange(baselineFrames, null);
            BaselineAmount.Text = miniBaselineDelta.HasValue ? HistoryChart.Signed(miniBaselineDelta.Value) : "—";
            BaselineStart.Text = UiText.T($"基准 {SystemClock.LocalMinute(baseline)} · 本机时间", $"Baseline {SystemClock.LocalMinute(baseline)} · Local time");
            BaselineSamples.Text = baselinePoints.Count == 0 ? UiText.T("等待首次成功采样", "Waiting for first successful sample") : UiText.T($"{baselinePoints.Count:N0} 次采样 · 实际 {SystemClock.Local(baselinePoints[0].Time):MM/dd HH:mm} → {SystemClock.Local(baselinePoints[^1].Time):MM/dd HH:mm}", $"{baselinePoints.Count:N0} samples · Observed {SystemClock.Local(baselinePoints[0].Time):MM/dd HH:mm} → {SystemClock.Local(baselinePoints[^1].Time):MM/dd HH:mm}");
            if (activeTask?.SettlementRequestedUtc != null) BaselineSamples.Text = UiText.T($"等待数据更新 {activeTask.SettlementSamples}/3 · 最多 10 分钟 · 并行用量可能计入", $"Waiting for source {activeTask.SettlementSamples}/3 · Up to 10 min · Parallel usage may count");
            BaselinePanel.ToolTip = UiText.T("持续保存成功刷新后的采样，重启后保留。首次采样为零点，按 UTC 月合计已观测增量；首次采样前和月界缺失的用量不补算。账户口径改变或整月无记录时不可计算。点击查看采样历史。", "Successful refreshes are recorded and retained after restart. The first sample starts at zero; observed changes are summed within UTC months. Usage before the first sample or missing at month boundaries is not estimated. Requires a consistent account basis with no missing months. Click to view sample history.");
            BaselineHistory.SetData(miniBaselineDelta.HasValue ? HistoryMath.RecordedSeries(baselineFrames, null) : Array.Empty<HistoryPoint>(), from: hasBaseline ? baseline : null, until: hasBaseline ? now : null);
            BaselineHistory.SetMarkers(activeTask?.Markers ?? new());
            if (preferences.HideAmounts) BaselineAmount.Text = "••••";
            var points = HistoryMath.Series(frames, null);
            decimal? net = HistoryMath.NetChange(points);
            HistoryNetGrowth.Text = $"{HistoryRanges.Label(preferences.HistoryRange)}净增长 {(preferences.HideAmounts ? "••••" : net.HasValue ? HistoryChart.Signed(net.Value) : "—")}";
            HistoryNetGrowth.ToolTip = net.HasValue ? "所选区间总用量的末次读数减去首次读数；未采集时段不补算。负变化可能包含源页面累计值归零或金额修正，不代表负消费。" : HistoryMath.NetChangeUnavailableReason(points);
            HistorySummary.Text = UiText.Translate(HistorySummary.Text);
            HistoryNetGrowth.Text = UiText.Translate(HistoryNetGrowth.Text);
            HistoryNetGrowth.ToolTip = UiText.Translate(HistoryNetGrowth.ToolTip?.ToString() ?? "");
            miniHistoryUpdated = now;
            MiniHistory.SetData(points, from: preferences.HistoryRange == "today" ? start : null, until: preferences.HistoryRange == "today" ? now : null);
            islandHistoryPoints = points;
            islandHistoryFrom = preferences.HistoryRange == "today" ? start : null;
            islandHistoryUntil = preferences.HistoryRange == "today" ? now : null;
            islandHistoryNetText = HistoryNetGrowth.Text;
            HistorySummary.Text = UiText.Translate(App.Demo ? "示例趋势 · 点击展开" : history?.LastError ?? $"{HistoryRanges.Label(preferences.HistoryRange)} · {frames.Count:N0} 次记录 · 点击展开");
            RefreshUsageProgress();
            if (preferences.DisplayMode == "island") RefreshIslandView();
            ExportStatusSummaryIfEnabled();
            if (recentSpikeDelta.HasValue && preferences.SpikeAlertEnabled && recentSpikeDelta.Value >= preferences.SpikeAmount)
                EvaluateReminders(force: true);
            if (tasksWindow != null) _ = tasksWindow.ReloadAsync();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (closing || request != miniRevision) return; HistorySummary.Text = "历史暂不可读 · 点击查看"; HistoryNetGrowth.Text = $"{HistoryRanges.Label(preferences.HistoryRange)}净增长 —"; islandHistoryPoints = Array.Empty<HistoryPoint>(); islandHistoryNetText = HistoryNetGrowth.Text; BaselineAmount.Text = "—"; BaselineSamples.Text = UiText.T("历史暂不可读", "History temporarily unavailable"); miniBaselineDelta = miniTrendDelta = miniTodayDelta = miniSecondaryDelta = recentBurnRatePerHour = recentSpikeDelta = null; RefreshUsageProgress(); }
    }

    private void HistoryViewChanged()
    {
        SavePreferences();
        _ = RefreshMiniHistoryAsync();
        if (recordingWindow != null) _ = recordingWindow.ReloadAsync();
    }

    private void ToggleRecordPoint(object sender, RoutedEventArgs e)
    {
        bool active = DateTimeOffset.TryParse(preferences.MeasurementBaselineUtc, out _);
        if (!PrepareTaskToggle(active)) return;
        if (active)
        {
            preferences.MeasurementBaselineUtc = "";
            recordingWindow?.Close();
            RecordPointButton.Content = UiText.T("开始任务计量", "Start measurement");
            miniBaselineDelta = null;
        }
        else
        {
            // Start at the click, never backdate the session to an old cached reading.
            DateTimeOffset point = measurementTasks!.Tasks.Single(t => t.EndUtc == null).StartUtc;
            preferences.MeasurementBaselineUtc = point.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
            RecordPointButton.Content = UiText.T("结束并保存计量", "End & save measurement");
        }
        RefreshMiniRecordDeltaButton();
        RefreshUsageProgress();
        SavePreferences();
        _ = RefreshMiniHistoryAsync();
        if (!active && monitor != null) _ = monitor.RefreshAsync();
        if (historyWindow != null) _ = historyWindow.ReloadAsync();
    }

    private void ToggleMiniRecordDelta(object sender, RoutedEventArgs e)
    {
        if (!HasActiveMeasurement) { RefreshMiniRecordDeltaButton(); RefreshUsageProgress(); return; }
        preferences.MiniShowRecordDelta = !preferences.MiniShowRecordDelta;
        RefreshMiniRecordDeltaButton();
        SavePreferences();
        RefreshUsageProgress();
    }

    private void RefreshMiniRecordDeltaButton()
    {
        if (!IsInitialized) return;
        bool active = HasActiveMeasurement;
        if (!active) preferences.MiniShowRecordDelta = false;
        MiniRecordDeltaButton.IsEnabled = true;
        MiniRecordDeltaButton.Content = UiText.T("月记录 / 热力图", "Months / Heatmap");
        MiniRecordDeltaButton.ToolTip = UiText.T("查看每日观测增量和月度归档", "View daily observed deltas and monthly archives");
    }

    private void OpenRecordingWindow(object sender, RoutedEventArgs e)
    {
        if (AmountDetailsHidden()) return;
        if (string.IsNullOrWhiteSpace(preferences.MeasurementBaselineUtc)) return;
        if (recordingWindow != null) { recordingWindow.Show(); recordingWindow.Activate(); return; }
        if (history == null && !App.Demo) return;
        recordingWindow = new HistoryWindow(history, demoHistory, preferences, HistoryViewChanged, true) { Owner = this };
        recordingWindow.Closed += (_, _) => recordingWindow = null;
        recordingWindow.Show();
    }

    private void OpenHistory(object sender, RoutedEventArgs e)
    {
        if (AmountDetailsHidden()) return;
        if (historyWindow != null) { historyWindow.Show(); historyWindow.Activate(); return; }
        if (history == null && !App.Demo) return;
        historyWindow = new HistoryWindow(history, demoHistory, preferences, HistoryViewChanged) { Owner = this };
        historyWindow.Closed += (_, _) => historyWindow = null;
        historyWindow.Show();
    }

    private static IReadOnlyList<HistoryFrame> CreateDemoHistory()
    {
        var result = new List<HistoryFrame>();
        DateTimeOffset now = DateTimeOffset.Now;
        DateTimeOffset monthStart = HistoryRanges.Start("month", now);
        for (int i = 0; i < 100; i++)
        {
            // In-memory synthetic month: zero at UTC month start, ending at the demo card total.
            decimal fraction = i / 99m;
            decimal first = decimal.Round(1200m * fraction, 2);
            decimal second = decimal.Round(34.56m * fraction, 2);
            DateTimeOffset time = monthStart.AddTicks((now - monthStart).Ticks * i / 99);
            result.Add(new HistoryFrame { Time = time, Period = HistoryRanges.Period(time), Cadence = Math.Max(60, (int)((now - monthStart).TotalSeconds / 99)), Total = first + second, Accounts = new() {
                new HistoryAccount { Name = "Example Enterprise", Login = "demo-emu", Cost = first },
                new HistoryAccount { Name = "Example Organization", Login = "demo-user", Cost = second }
            }, Models = i == 90 ? new() {
                new HistoryModel { Name = "Gemini", Cost = 610.00m },
                new HistoryModel { Name = "MAI Code", Cost = 265.00m },
                new HistoryModel { Name = "Avocet", Cost = 102.00m },
                new HistoryModel { Name = "Sol", Cost = 44.00m },
                new HistoryModel { Name = "Other", Cost = 15.00m }
            } : null });

        }
        return result;
    }

#if ENABLE_REVIEW_HARNESS
    private async Task ReviewHistoryAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        foreach (string mode in new[] { "compact", "full" })
        {
            SetDisplayMode(mode); SetDisplayMode("mini");
            var saved = System.Text.Json.JsonSerializer.Deserialize<Preferences>(System.Text.Json.JsonSerializer.Serialize(preferences))!;
            SettingsPolicy.Normalize(saved);
            if (saved.MiniReturnMode != mode) throw new InvalidOperationException("Mini return persistence failed: " + mode);
            preferences.MiniReturnMode = saved.MiniReturnMode;
            ExpandMini(this, new RoutedEventArgs());
            if (preferences.DisplayMode != mode || (DetailsPanel.Visibility == Visibility.Collapsed) != (mode == "compact")) throw new InvalidOperationException("Mini restore failed: " + mode);
        }
        preferences.MeasurementBaselineUtc = demoHistory![demoHistory.Count / 2].Time.ToUniversalTime().ToString("O");
        SetDisplayMode("compact");
        await RefreshMiniHistoryAsync();
        await Task.Delay(180);
        if (BaselinePanel.Visibility != Visibility.Visible || BaselineAmount.Text == "—") throw new InvalidOperationException("Baseline card did not render");
        preferences.MiniShowRecordDelta = false;
        RefreshUsageProgress();
        string miniWithoutRecord = MiniUsageProgress.Text;
        ToggleMiniRecordDelta(this, new RoutedEventArgs());
        if (!preferences.MiniShowRecordDelta || MiniDisplay.Value != miniBaselineDelta || !MiniDisplay.RecordedPeriod || FullAmount.Value != data!.Total) throw new InvalidOperationException("Mini recorded delta opt-in failed");
        SetDisplayMode("mini");
        await Task.Delay(100);
        Capture(Path.Combine(directory, "mini-recorded-period.png"));
        ToggleMiniRecordDelta(this, new RoutedEventArgs());
        if (preferences.MiniShowRecordDelta || MiniUsageProgress.Text != miniWithoutRecord || MiniDisplay.Value != data!.Total || MiniDisplay.RecordedPeriod) throw new InvalidOperationException("Mini recorded delta opt-out failed");
        SetDisplayMode("compact");
        Capture(Path.Combine(directory, "baseline-compact.png"));
        string beforeRangeChange = BaselineAmount.Text;
        preferences.HistoryRange = "today"; await RefreshMiniHistoryAsync();
        if (BaselineAmount.Text != beforeRangeChange) throw new InvalidOperationException("Baseline incorrectly depends on history range");
        OpenRecordingWindow(this, new RoutedEventArgs());
        OpenHistory(this, new RoutedEventArgs());
        if (recordingWindow == null || historyWindow == null || ReferenceEquals(recordingWindow, historyWindow)) throw new InvalidOperationException("Independent recording window failed");
        await recordingWindow.ReloadAsync(); await Task.Delay(200);
        CaptureControl(recordingWindow, Path.Combine(directory, "recording-history.png"));
        recordingWindow.Width = 730; await Task.Delay(100);
        CaptureControl(recordingWindow, Path.Combine(directory, "recording-history-narrow.png"));
        historyWindow.Close();
        int originalSamples = demoHistory.Count;
        ToggleRecordPoint(this, new RoutedEventArgs()); await RefreshMiniHistoryAsync();
        if (recordingWindow != null || BaselinePanel.Visibility != Visibility.Collapsed || demoHistory.Count != originalSamples) throw new InvalidOperationException("Record point removal failed");
        var clickTime = DateTimeOffset.UtcNow;
        ToggleRecordPoint(this, new RoutedEventArgs()); await RefreshMiniHistoryAsync();
        if (!DateTimeOffset.TryParse(preferences.MeasurementBaselineUtc, out var freshPoint) || freshPoint < clickTime || BaselineAmount.Text != "—") throw new InvalidOperationException("New record point reused cached data");
        preferences.MeasurementBaselineUtc = demoHistory[demoHistory.Count / 2].Time.ToUniversalTime().ToString("O");
        await RefreshMiniHistoryAsync();
        File.WriteAllText(Path.Combine(directory, "feature-checks.txt"), "PASS: compact/full mini return; serialized return mode; independent baseline card and window; removal retains samples; new point never backdates cached data; baseline delta=" + BaselineAmount.Text);
        preferences.HistoryRange = "month"; SetDisplayMode("full"); await RefreshMiniHistoryAsync();
        var window = new HistoryWindow(null, demoHistory) { Width = 960, Height = 680 };
        window.Show();
        await window.ReloadAsync();
        await Task.Delay(250);
        CaptureControl(window, Path.Combine(directory, "history-cumulative.png"));
        window.HoverForReview();
        await Task.Delay(100);
        CaptureControl(window, Path.Combine(directory, "history-hover.png"));
        window.ShowChangesForReview();
        await Task.Delay(150);
        CaptureControl(window, Path.Combine(directory, "history-changes.png"));
        window.Close();
        var today = new HistoryWindow(null, demoHistory, new Preferences { HistoryRange = "today" }) { Width = 960, Height = 680 };
        today.Show(); await today.ReloadAsync(); await Task.Delay(150);
        CaptureControl(today, Path.Combine(directory, "history-today.png"));
        today.Width = 730; await Task.Delay(150);
        CaptureControl(today, Path.Combine(directory, "history-today-narrow.png"));
        today.Close();
        Capture(Path.Combine(directory, "widget-history.png"));
        DetailsPanel.Visibility = Visibility.Collapsed;
        await Task.Delay(180);
        Capture(Path.Combine(directory, "widget-compact.png"));
        DetailsPanel.Visibility = Visibility.Visible;
        TogglePhotoBackground(this, new RoutedEventArgs());
        await Task.Delay(180);
        Capture(Path.Combine(directory, "widget-plain.png"));
        TogglePhotoBackground(this, new RoutedEventArgs());
        var empty = new HistoryWindow(null, Array.Empty<HistoryFrame>());
        empty.Show(); await empty.ReloadAsync(); await Task.Delay(150);
        CaptureControl(empty, Path.Combine(directory, "history-empty.png")); empty.Close();
        var single = new HistoryWindow(null, demoHistory!.TakeLast(1).ToList());
        single.Show(); await single.ReloadAsync(); await Task.Delay(150);
        CaptureControl(single, Path.Combine(directory, "history-one-point.png")); single.Close();
    }

#endif
}
