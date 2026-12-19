using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace CopilotPulse;

public partial class MainWindow
{
    private readonly DispatcherTimer updateTimer = new() { Interval = TimeSpan.FromMinutes(1) };
    private readonly CancellationTokenSource updateCancel = new();
    private readonly UpdateService autoUpdates = new();
    private AutoUpdateState updateState = new();
    private UpdateRelease? availableUpdate;
    private UpdateWindow? updateWindow;
    private AboutWindow? aboutWindow;
    private string? stagedInstaller;
    private bool checkingUpdate, freshUpdateCheck, installingUpdate;

    private static bool IsLocalWorkspacePreview => typeof(App).Assembly.GetName().Version is { Revision: > 0 };
    private static readonly SolidColorBrush WarningForegroundBrush = CreateFrozenBrush(255, 215, 122);
    private static readonly SolidColorBrush WarningBackgroundBrush = CreateFrozenBrush(56, 42, 18);

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private void StartAutomaticUpdates()
    {
        if (App.Demo || App.Smoke || IsLocalWorkspacePreview) return; // Local preview must not install production releases.
        _ = Task.Run(() => UpdatePolicy.CleanupStaleStaging());
        updateState = Store.Read<AutoUpdateState>("update-state.json") ?? new();
        if (!Version.TryParse(updateState.Version, out var pending) || pending <= UpdatePolicy.Current)
        {
            AutoUpdatePolicy.Observe(updateState, null, preferences.UpdateRepository, DateTimeOffset.UtcNow);
            updateState.LastAttemptUtc = null;
            Store.Write("update-state.json", updateState);
        }
        RefreshUpdateBadge();
        updateTimer.Tick += async (_, _) => await PollUpdatesAsync();
        updateTimer.Start();
        _ = PollUpdatesAsync();
    }
    private void StopAutomaticUpdates()
    {
        updateTimer.Stop(); updateCancel.Cancel(); updateWindow?.Close(); aboutWindow?.Close();
    }
    private async Task PollUpdatesAsync()
    {
        if (closing || checkingUpdate || installingUpdate || updateWindow != null) return;
        checkingUpdate = true;
        try
        {
            string repository = UpdatePolicy.Repository(preferences.UpdateRepository);
            if (updateState.Repository != repository) { updateState = new(); availableUpdate = null; stagedInstaller = null; freshUpdateCheck = false; }
            if (AutoUpdatePolicy.CheckDue(updateState, DateTimeOffset.UtcNow))
            {
                updateState.LastAttemptUtc = DateTimeOffset.UtcNow;
                Store.Write("update-state.json", updateState);
                freshUpdateCheck = false;
                var release = await autoUpdates.CheckAsync(repository, updateCancel.Token);
                if (closing || repository != UpdatePolicy.Repository(preferences.UpdateRepository)) return;
                if (availableUpdate != release) stagedInstaller = null;
                availableUpdate = release; freshUpdateCheck = true;
                AutoUpdatePolicy.Observe(updateState, release, repository, DateTimeOffset.UtcNow);
                Store.Write("update-state.json", updateState);
                RefreshUpdateBadge();
            }
            if (availableUpdate != null && freshUpdateCheck && !updateState.Acknowledged && stagedInstaller == null)
                stagedInstaller = await autoUpdates.DownloadAsync(availableUpdate, updateCancel.Token);
            if (!closing && updateWindow == null && AutoUpdatePolicy.InstallDue(updateState, availableUpdate, DateTimeOffset.UtcNow, freshUpdateCheck) && stagedInstaller != null)
            {
                installingUpdate = true;
                RefreshUpdateBadge();
                try { await UpdateHandoff.LaunchAsync(stagedInstaller, availableUpdate!); if (!closing) Application.Current.Shutdown(); }
                catch { installingUpdate = false; stagedInstaller = null; freshUpdateCheck = false; }
            }
        }
        catch (Exception) { /* Retain the notice; retry on the next hourly check. No installation after a failed check. */ freshUpdateCheck = false; }
        finally { checkingUpdate = false; if (!closing) RefreshUpdateBadge(); }
    }
    private void RefreshUpdateBadge()
    {
        bool visible = Version.TryParse(updateState.Version, out var version) && version > UpdatePolicy.Current && updateState.Repository == UpdatePolicy.Repository(preferences.UpdateRepository);
        NewVersionButton.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        System.Windows.Controls.Grid.SetRow(HeaderActions, visible ? 1 : 0);
        System.Windows.Controls.Grid.SetColumn(HeaderActions, visible ? 0 : 1);
        System.Windows.Controls.Grid.SetColumnSpan(HeaderActions, visible ? 2 : 1);
        HeaderActions.HorizontalAlignment = HorizontalAlignment.Right;
        HeaderActions.Margin = visible ? new Thickness(0, 8, 0, 0) : new Thickness(0);
        NewVersionButton.IsEnabled = !installingUpdate;
        NewVersionButton.Content = UiText.T("有新版本", "Update");
        string deadline = updateState.FirstSeenUtc.HasValue ? (updateState.FirstSeenUtc.Value + AutoUpdatePolicy.GracePeriod).ToLocalTime().ToString("MM-dd HH:mm") : "—";
        NewVersionButton.ToolTip = UiText.T($"版本 {updateState.Version} · " + (updateState.Acknowledged ? "点击手动更新" : $"未点击将在 {deadline} 自动安装并重启"), $"Version {updateState.Version} · " + (updateState.Acknowledged ? "Click to install" : $"Automatic install and restart at {deadline} unless opened"));
    }
    internal void OpenAbout()
    {
        if (aboutWindow != null) { aboutWindow.Activate(); return; }
        aboutWindow = new AboutWindow(preferences, OpenUpdates) { Owner = this };
        aboutWindow.Closed += (_, _) => aboutWindow = null;
        aboutWindow.Show();
    }
    private void NewVersionClick(object sender, RoutedEventArgs e) => OpenUpdates();
    internal void OpenUpdates()
    {
        if (IsLocalWorkspacePreview) { MessageBox.Show(this, UiText.T("当前是本地测试版。在线更新已暂停，请完成本地测试后再更新。", "This is a local preview. Online updates are paused until local testing is complete."), "Copilot Pulse"); return; }
        if (installingUpdate) return;
        if (updateWindow != null) { updateWindow.Activate(); return; }
        if (updateState.FirstSeenUtc.HasValue) { updateState.Acknowledged = true; if (!App.Demo && !App.Smoke) Store.Write("update-state.json", updateState); }
        RefreshUpdateBadge();
        updateWindow = new UpdateWindow(preferences, availableUpdate, stagedInstaller) { Owner = this };
        updateWindow.Closed += (_, _) => { updateWindow = null; RefreshUpdateBadge(); };
        updateWindow.Show();
    }
    private void RefreshUsageProgress()
    {
        var formatted = UsageProgressPolicy.Format(data, preferences, DateTimeOffset.UtcNow, Money);
        string text = formatted.FullText;
        string mini = formatted.MiniText;
        UsageProgress.Text = text;
        UsageProgress.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        bool warningActive = data != null && usageWarnings.Active(data, preferences).Count > 0;
        if (warningActive)
        {
            UsageProgress.Foreground = WarningForegroundBrush;
            MiniUsageProgress.Foreground = WarningForegroundBrush;
            MiniUsageProgress.FontWeight = FontWeights.Bold;
            MiniUsageProgress.Background = WarningBackgroundBrush;
            MiniUsageProgress.Padding = new Thickness(4, 1, 4, 1);
            mini = "⚠ " + mini;
        }
        else
        {
            UsageProgress.SetResourceReference(TextBlock.ForegroundProperty, "SkinAccent");
            MiniUsageProgress.SetResourceReference(TextBlock.ForegroundProperty, "SkinText");
            MiniUsageProgress.FontWeight = FontWeights.Normal;
            MiniUsageProgress.Background = Brushes.Transparent;
            MiniUsageProgress.Padding = new Thickness(0);
        }
        if (ShowMiniTaskDelta)
        {
            string recorded = !miniBaselineDelta.HasValue
                    ? UiText.T("任务增量 · 等待有效采样", "Task delta · Waiting for valid samples")
                    : UiText.T("任务计量增量", "Measured task delta");
            mini = warningActive ? $"⚠ {recorded}" : recorded;
        }
        if (ShowMiniHistoryDelta) mini = MiniMetricCaption + (miniTrendDelta.HasValue ? UiText.T(" · 观测增量", " · Observed delta") : UiText.T(" · 等待采样", " · Waiting for samples"));
        if (preferences.MiniDualMetrics)
        {
            string FormatDelta(decimal? value) => preferences.HideAmounts ? "••••" : value.HasValue ? HistoryChart.Signed(value.Value) : "—";
            string key = EffectiveMiniSecondaryMetric;
            string secondary = key == "total" ? UiText.T("本月 ", "Month ") + (data == null ? "—" : Money(data.Total))
                : key == "task" ? UiText.T("任务 Δ ", "Task Δ ") + FormatDelta(miniBaselineDelta)
                : key == "rate" ? UiText.T("速率 ", "Rate ") + (preferences.HideAmounts ? "••••" : recentBurnRatePerHour.HasValue ? $"${recentBurnRatePerHour.Value:0.00}/h" : "—")
                : key == "model" ? (ModelSpendAnalytics.Summarize(data)?.TopModel is { } top ? UiText.T($"主力 {top.Name} {top.SharePercent:0}%", $"Top {top.Name} {top.SharePercent:0}%") : UiText.T("主力 —", "Top —"))
                : UiText.Range(key) + " Δ " + FormatDelta(key == "today" ? miniTodayDelta : miniSecondaryDelta);
            mini = (warningActive ? "⚠ " : "") + secondary;
            MiniUsageProgress.FontWeight = warningActive ? FontWeights.Bold : FontWeights.SemiBold;
        }
        MiniUsageProgress.Text = mini;
        MiniUsageProgress.Visibility = string.IsNullOrEmpty(mini) ? Visibility.Collapsed : Visibility.Visible;
        MiniUsageProgress.ToolTip = text;
        RefreshPacingBar();
        UpdateTaskbarProgress();
        RefreshNumericState();
    }

    private void UpdateTaskbarProgress()
    {
        if (!IsInitialized) return;
        bool showInTaskbar = SettingsPolicy.ShouldShowInTaskbar(preferences.DisplayMode, preferences.TaskbarProgressMode, Topmost);
        bool showProgress = showInTaskbar && preferences.TaskbarProgressMode != "off";
        if (ShowInTaskbar != showInTaskbar) ShowInTaskbar = showInTaskbar;
        if (!showProgress || data?.Ok != true)
        {
            TaskbarProgress.ProgressState = System.Windows.Shell.TaskbarItemProgressState.None;
            TaskbarProgress.ProgressValue = 0;
            return;
        }
        var pacing = QuotaForecasting.PacingWithDefault(data, preferences, DateTimeOffset.UtcNow);
        double ratio;
        System.Windows.Shell.TaskbarItemProgressState state;
        if (pacing != null)
        {
            ratio = (double)pacing.UsedRatio;
            state = pacing.Status == "exceeded" ? System.Windows.Shell.TaskbarItemProgressState.Error
                : pacing.Status == "ahead" || ratio >= 0.75 ? System.Windows.Shell.TaskbarItemProgressState.Paused
                : System.Windows.Shell.TaskbarItemProgressState.Normal;
        }
        else
        {
            var maxPct = data.Accounts.Select(SettingsPolicy.QuotaPercent).Where(p => p.HasValue).Select(p => p!.Value).DefaultIfEmpty(0m).Max();
            if (maxPct <= 0m)
            {
                TaskbarProgress.ProgressState = System.Windows.Shell.TaskbarItemProgressState.None;
                TaskbarProgress.ProgressValue = 0;
                return;
            }
            ratio = (double)(maxPct / 100m);
            state = ratio >= 1.0 ? System.Windows.Shell.TaskbarItemProgressState.Error
                : ratio >= 0.75 ? System.Windows.Shell.TaskbarItemProgressState.Paused
                : System.Windows.Shell.TaskbarItemProgressState.Normal;
        }
        TaskbarProgress.ProgressState = state;
        TaskbarProgress.ProgressValue = Math.Clamp(ratio, 0.0, 1.0);
    }

    private bool pacingShimmerRunning;
    private double lastPacingFillWidth;
    private bool miniPacingBreathing;
    private double lastMiniFillWidth;

    private void PacingTrackSizeChanged(object sender, SizeChangedEventArgs e) => RefreshPacingBar();

    private void StopPacingAnimations()
    {
        if (pacingShimmerRunning)
        {
            pacingShimmerRunning = false;
            PacingShimmerTransform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, null);
            PacingShimmer.Opacity = 0;
        }
        if (miniPacingBreathing)
        {
            miniPacingBreathing = false;
            MiniPacingFill.BeginAnimation(OpacityProperty, null);
            MiniPacingFill.Opacity = 1;
            MiniPacingShimmerTransform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, null);
            MiniPacingShimmer.Opacity = 0;
        }
    }

    private void RefreshPacingBar()
    {
        if (!IsInitialized) return;
        var pacing = QuotaForecasting.PacingWithDefault(data, preferences, DateTimeOffset.UtcNow);
        if (pacing == null)
        {
            PacingBar.Visibility = Visibility.Collapsed;
            MiniPacingBar.Visibility = Visibility.Collapsed;
            StopPacingAnimations();
            return;
        }
        PacingBar.Visibility = Visibility.Visible;
        MiniPacingBar.Visibility = Visibility.Visible;
        double usedRatio = Math.Clamp((double)pacing.UsedRatio, 0, 1);
        double elapsedRatio = Math.Clamp((double)pacing.ElapsedRatio, 0, 1);
        double trackWidth = PacingTrack.ActualWidth;
        double fillWidth = 0;
        if (trackWidth > 0)
        {
            fillWidth = trackWidth * usedRatio;
            PacingFill.Width = fillWidth;
            double markerX = Math.Clamp(trackWidth * elapsedRatio - 1, 0, Math.Max(0, trackWidth - 2));
            PacingTimeMarker.Margin = new Thickness(markerX, 0, 0, 0);
        }
        double miniFillWidth = 0;
        if (MiniPacingBar.ActualWidth > 0)
        {
            miniFillWidth = MiniPacingBar.ActualWidth * usedRatio;
            MiniPacingFill.Width = miniFillWidth;
        }

        var fillGrad = pacing.Status is "exceeded" or "ahead"
            ? new System.Windows.Media.LinearGradientBrush(
                ((System.Windows.Media.SolidColorBrush)Brush("#E1B663")).Color,
                ((System.Windows.Media.SolidColorBrush)Brush("#F09380")).Color,
                new Point(0, 0.5), new Point(1, 0.5))
            : new System.Windows.Media.LinearGradientBrush(
                ((System.Windows.Media.SolidColorBrush)Brush(SkinTheme.Current.Accent)).Color,
                ((System.Windows.Media.SolidColorBrush)Brush(SkinTheme.Current.Secondary)).Color,
                new Point(0, 0.5), new Point(1, 0.5));
        fillGrad.Freeze();
        PacingFill.Background = fillGrad;
        MiniPacingFill.Background = fillGrad;

        bool animate = IsVisible && !PlatformRuntime.SessionLocked && !preferences.ReduceMotion && SkinTheme.Current.Id != "eink" && SystemParameters.ClientAreaAnimation;
        bool animateMain = animate && preferences.DisplayMode is "full" or "compact" && fillWidth > 4;
        bool animateMini = animate && preferences.DisplayMode == "mini" && miniFillWidth > 4;
        int gpuFps = PlatformRuntime.CurrentPower().OnBattery ? 30 : 60;
        if (animateMain)
        {
            if (!pacingShimmerRunning || Math.Abs(fillWidth - lastPacingFillWidth) > 8)
            {
                pacingShimmerRunning = true;
                lastPacingFillWidth = fillWidth;
                PacingShimmer.Opacity = 0.95;
                var sweep = new System.Windows.Media.Animation.DoubleAnimation(-72, Math.Max(72, fillWidth + 32), TimeSpan.FromMilliseconds(2200))
                {
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
                };
                System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(sweep, gpuFps);
                PacingShimmerTransform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, sweep);
            }
        }
        else if (pacingShimmerRunning)
        {
            pacingShimmerRunning = false;
            PacingShimmerTransform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, null);
            PacingShimmer.Opacity = 0;
        }

        if (animateMini)
        {
            if (!miniPacingBreathing || Math.Abs(miniFillWidth - lastMiniFillWidth) > 8)
            {
                miniPacingBreathing = true;
                lastMiniFillWidth = miniFillWidth;
                var breath = new System.Windows.Media.Animation.DoubleAnimation(0.72, 1.0, TimeSpan.FromMilliseconds(2200))
                {
                    AutoReverse = true,
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
                };
                System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(breath, gpuFps);
                MiniPacingFill.BeginAnimation(OpacityProperty, breath);

                MiniPacingShimmer.Opacity = 0.95;
                var miniSweep = new System.Windows.Media.Animation.DoubleAnimation(-44, Math.Max(44, miniFillWidth + 24), TimeSpan.FromMilliseconds(2200))
                {
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
                };
                System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(miniSweep, gpuFps);
                MiniPacingShimmerTransform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, miniSweep);
            }
        }
        else if (miniPacingBreathing)
        {
            miniPacingBreathing = false;
            MiniPacingFill.BeginAnimation(OpacityProperty, null);
            MiniPacingFill.Opacity = 1;
            MiniPacingShimmerTransform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, null);
            MiniPacingShimmer.Opacity = 0;
        }

        string paceTag = pacing.Status switch
        {
            "exceeded" => UiText.T("已超出参考金额", "Above target"),
            "ahead" => UiText.T("消耗偏快", "Ahead of pace"),
            "under" => UiText.T("低于时间进度", "Under pace"),
            _ => UiText.T("节奏均衡", "On track")
        };
        if (preferences.HideAmounts)
        {
            PacingLabel.Text = UiText.T($"月时间 {pacing.ElapsedRatio * 100:0.#}% · {paceTag}", $"Month {pacing.ElapsedRatio * 100:0.#}% · {paceTag}");
        }
        else
        {
            string refLabel = pacing.IsDefaultBudget ? UiText.T($" · 默认参考 {Money(pacing.Budget)}", $" · Ref {Money(pacing.Budget)}") : "";
            PacingLabel.Text = UiText.T(
                $"时间 {pacing.ElapsedRatio * 100:0.#}% · {paceTag} · 剩余日均 {Money(pacing.DailyAllowanceRemaining)}{refLabel}",
                $"Time {pacing.ElapsedRatio * 100:0.#}% · {paceTag} · {Money(pacing.DailyAllowanceRemaining)}/day left{refLabel}");
        }
        PacingBar.ToolTip = UiText.T(
            $"白线为本月已过时间比例（{pacing.ElapsedRatio * 100:0.#}%），进度条为当前金额占比（{pacing.UsedRatio * 100:0.#}%）。",
            $"Marker shows elapsed month ({pacing.ElapsedRatio * 100:0.#}%); bar shows spend ({pacing.UsedRatio * 100:0.#}%).");
    }
}
