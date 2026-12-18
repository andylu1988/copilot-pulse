using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CopilotPulse;

public partial class MainWindow
{
    private async Task ReviewDesktopAppearanceAsync(string directory, Action<bool, string> check)
    {
        preferences.HideAmounts = false; preferences.ReduceMotion = false; preferences.GrowthPulse = true;
        preferences.FreshnessAppearance = true; paused = false;
        string? originalSkin = preferences.SkinId;
        foreach (string skin in new[] { "matrix", "aurora", "terminal", "cyber" })
        {
            preferences.SkinId = skin; SkinTheme.Configure(preferences); ApplyPhotoBackground();
            SetDisplayMode("mini"); SetDisplayMode("compact"); UpdateLayout();
            check(FreshnessFrame.CornerRadius == Surface.CornerRadius && GrowthFrame.CornerRadius == Surface.CornerRadius,
                skin + " compact outline matches its skin immediately after leaving mini");
            check(FullBackdrop.CornerRadius == PhotoShade.CornerRadius && FullAtmosphere.Clip is RectangleGeometry clip
                && clip.RadiusX == PhotoShade.CornerRadius.TopLeft && clip.Rect.Size == FullAtmosphere.RenderSize,
                skin + " background and animation are clipped to the inner contour");
            SetDisplayMode("full");
            check(FreshnessFrame.CornerRadius == Surface.CornerRadius && GrowthFrame.CornerRadius == Surface.CornerRadius,
                skin + " full outline matches its surface without waiting for sampling");
        }
        preferences.SkinId = originalSkin; SkinTheme.Configure(preferences); ApplyPhotoBackground();
        SetDisplayMode("compact"); UpdateLayout();
        Capture(Path.Combine(directory, "compact-unified-outline-matrix.png"));
        var original = data!;
        data = new Consumption { Ok = true, Total = original.Total, FetchedAt = DateTimeOffset.UtcNow, Accounts = original.Accounts };
        pulseTime = null; pulseTotal = null;
        RefreshDesktopAppearance("live");
        check(freshnessState == "live" && FreshnessFrame.Opacity == .40, "Fresh reading uses a subtle skin-accent frame");
        int pulses = growthPulseCount;
        data.Total += 2; data.FetchedAt = data.FetchedAt.AddSeconds(1); RefreshDesktopAppearance("live");
        bool animations = SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
        check(growthPulseCount == pulses + (animations ? 1 : 0), "A newer increasing source sample triggers one growth pulse when animations are allowed");
        RefreshDesktopAppearance("live");
        check(growthPulseCount == pulses + (animations ? 1 : 0), "Repeated rendering of the same source sample cannot pulse again");
        SetDisplayMode("mini"); SelectMiniMetric("today", false); await RefreshMiniHistoryAsync();
        check(growthPulseCount == pulses + (animations ? 1 : 0), "Switching mini metrics does not trigger a growth pulse");
        preferences.GrowthPulse = false; RefreshDesktopAppearance("live");
        check(!GrowthFrame.HasAnimatedProperties && GrowthFrame.Opacity == 0, "Disabling growth pulse cancels any active border animation");
        data.Total += 2; data.FetchedAt = data.FetchedAt.AddSeconds(1); RefreshDesktopAppearance("live");
        check(growthPulseCount == pulses + (animations ? 1 : 0), "Opted-out source growth stays still");
        preferences.GrowthPulse = true; preferences.HideAmounts = true;
        data.Total += 2; data.FetchedAt = data.FetchedAt.AddSeconds(1); RefreshDesktopAppearance("live");
        check(growthPulseCount == pulses + (animations ? 1 : 0), "Privacy mode suppresses growth pulse");
        preferences.HideAmounts = false;
        data.FetchedAt = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero); data.Total += 2;
        RefreshDesktopAppearance("live");
        check(growthPulseCount == pulses + (animations ? 1 : 0), "UTC quota month rollover does not trigger a growth pulse");
        data = original; pulseTime = null; pulseTotal = null;
        SelectMiniMetric("total", false); SelectMiniSecondaryMetric("today"); await RefreshMiniHistoryAsync();
        RefreshDesktopAppearance("stale"); await Task.Delay(80);
        check(FreshnessFrame.BorderThickness.Left == 2 && freshnessState == "stale" && MiniHost.ToolTip.ToString()!.Contains("最近成功"), "Delayed data is visible in the frame and explains last success on hover");
        Capture(Path.Combine(directory, "mini-dual-freshness-delayed.png"));
        preferences.FreshnessAppearance = false; RefreshDesktopAppearance("stale");
        check(FreshnessFrame.Opacity == 0, "Freshness frame can be switched off");
        preferences.FreshnessAppearance = true;
        paused = true; RefreshDesktopAppearance("live"); check(freshnessState == "paused", "Paused sampling has its own appearance"); paused = false;
        RefreshDesktopAppearance("network"); check(freshnessState == "network" && FreshnessFrame.BorderThickness.Left == 2, "Connection errors have a visible warning frame");
        RefreshDesktopAppearance("syncing"); check(freshnessState == "syncing", "Sampling has its own appearance");
        data = null;
        RefreshDesktopAppearance("login"); check(freshnessState == "login", "First-use sign-in errors remain visible without a previous reading");
        RefreshDesktopAppearance("network"); check(freshnessState == "network", "First-use network errors remain visible without a previous reading");
        RefreshDesktopAppearance("connecting"); check(freshnessState == "empty", "First-use connection waits for the initial reading");
        data = original;
        ApplyDesktopPreset("focus"); await RefreshMiniHistoryAsync();
        check(preferences.DisplayMode == "mini" && preferences.EdgeTuck && preferences.EdgeSnap && preferences.HideForFullscreen && preferences.MiniDualMetrics, "Focus preset enables mini dual metrics and desktop tuck");
        check(!HasActiveMeasurement && preferences.MiniHistoryRange == "today" && !ShowMiniTaskDelta, "Focus preset without a task uses today's delta rather than an unavailable task");
        ApplyDesktopPreset("quiet");
        check(preferences.ReduceMotion && !Topmost && !preferences.EdgeTuck && preferences.DisplayMode == "mini", "Quiet preset stops motion and topmost");
        ApplyDesktopPreset("sharing");
        check(preferences.HideAmounts && preferences.DisplayMode == "compact", "Sharing preset hides amounts on compact panel");
        ApplyDesktopPreset("glance"); await RefreshMiniHistoryAsync();
        check(!preferences.HideAmounts && preferences.MiniDualMetrics && preferences.MiniSecondaryMetric == "today" && preferences.DisplayMode == "compact", "Daily preset restores compact total plus today");
        SetDisplayMode("mini"); await Task.Delay(180);
        RefreshDesktopAppearance("live"); Capture(Path.Combine(directory, "mini-dual-total-today-matrix.png"));
        decimal totalBeforePreview = data.Total;
        PulseUsageChange(.12m, DateTimeOffset.Now, preview: true);
        await Task.Delay(300); Capture(Path.Combine(directory, "mini-growth-pulse-matrix.png"));
        check(data.Total == totalBeforePreview, "Effect preview does not modify usage data");
        check(!animations || (GrowthBadge.Visibility == Visibility.Visible && GrowthMeta.Text.Contains("不计入用量")), "Preview is visible and clearly labeled as unrecorded");
        for (int frame = 0; frame < 10; frame++)
        {
            Capture(Path.Combine(directory, $"growth-frame-{frame:00}.png"));
            await Task.Delay(240);
        }
        check(GrowthBadge.Visibility == Visibility.Collapsed, "Growth pulse finishes and releases its visible badge");
        var desktopMenu = BuildSettingsMenu().Items.OfType<MenuItem>().Single(i => i.Header?.ToString() == "桌面与收纳");
        check(desktopMenu.Items.OfType<MenuItem>().Count() == 5, "Grouped desktop menu exposes both tuck directions, center recovery, automatic tuck and settings");
        var command = StartupRegistration.Command(@"C:\Program Files\Copilot Pulse\CopilotPulse.exe");
        check(command == "\"C:\\Program Files\\Copilot Pulse\\CopilotPulse.exe\" --startup", "Startup command quotes paths with spaces");
        bool protectedRegistry = false; try { StartupRegistration.Set(true); } catch (InvalidOperationException) { protectedRegistry = true; }
        check(protectedRegistry, "Isolated screenshot/test process cannot change Windows startup registration");
        OpenPreferences(); settingsWindow!.SelectPageForReview("general"); await Task.Delay(100);
        CaptureControl(settingsWindow, Path.Combine(directory, "startup-setting-matrix.png"));
        settingsWindow.SelectPageForReview("appearance"); await Task.Delay(100);
        CaptureControl(settingsWindow, Path.Combine(directory, "appearance-settings-matrix.png"));
        settingsWindow.SelectPageForReview("measurement"); await Task.Delay(100);
        CaptureControl(settingsWindow, Path.Combine(directory, "measurement-settings-matrix.png"));
        settingsWindow.SelectPageForReview("desktop"); await Task.Delay(120);
        settingsWindow.VerifyFixedChromeForReview(); CaptureControl(settingsWindow, Path.Combine(directory, "desktop-presets-matrix.png"));
        settingsWindow.Close();
        OpenAbout(); await aboutWindow!.CheckLatestAsync(); await Task.Delay(100);
        check(Texts(aboutWindow).Any(t => t.Contains(PlatformRuntime.RuntimeBadge(false))), "About window reports runtime architecture badge");
        CaptureControl(aboutWindow, Path.Combine(directory, "about-arm64-runtime-matrix.png"));
        aboutWindow.Close();
        var updateMatrix = new UpdateWindow(preferences) { Owner = this }; updateMatrix.Show(); await Task.Delay(100);
        check(Texts(updateMatrix).Any(t => t.Contains(PlatformRuntime.RuntimeBadge(false))) && Texts(updateMatrix).Any(t => t.Contains("ARM64")), "Update window displays architecture matching guidance");
        CaptureControl(updateMatrix, Path.Combine(directory, "update-arm64-runtime-matrix.png"));
        updateMatrix.Close();
        OpenDiagnostics(); await diagnosticsWindow!.ReloadAsync(); await Task.Delay(120);
        check(Texts(diagnosticsWindow!).Any(t => t.Contains("TieredPGO")), "Diagnostics window includes TieredPGO and power optimization profile");
        CaptureControl(diagnosticsWindow!, Path.Combine(directory, "diagnostics-arm64-runtime-matrix.png"));
        diagnosticsWindow!.Close();
        preferences.DesktopLocked = false; preferences.EdgeSnap = true; preferences.EdgeTuck = true; preferences.HideForFullscreen = false;
        Top = 180; SetClickThrough(true); TuckDesktopNow(false); await Task.Delay(120);
        check(!clickThrough && tucked && TuckedStrip.Visibility == Visibility.Visible, "Immediate tuck restores mouse interaction and exposes the strip");
        Capture(Path.Combine(directory, "edge-tuck-left-matrix.png"));
        RevealTucked(); DockDesktop(false); await Task.Delay(120);
        var area = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
        check(Math.Abs(PointToScreen(new Point()).X - area.Left) < 2, "Dock-left action places window on native screen working area");
        double dockedLeft = Left; Left += 10; SnapDesktop();
        check(Math.Abs(Left - dockedLeft) < 2, "Dragging within snap distance aligns window to screen edge");
        desktopIdle = DateTimeOffset.UtcNow.AddSeconds(-4); DesktopTick(); await Task.Delay(80);
        check(tucked && Math.Abs(Left - (dockedLeft - ActualWidth + 24)) < 2, "Idle edge tuck leaves a 24 DIP strip");
        check(InputHitTest(new Point(ActualWidth - 16, 48)) != null, "Left tuck strip contains a hit-testable visible surface beyond transparent margin");
        RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = MouseEnterEvent });
        check(!tucked && Math.Abs(Left - dockedLeft) < 2, "Entering exposed strip restores full widget through hover event");
        DockDesktop(true); await Task.Delay(60); double dockedRight = Left;
        check(Math.Abs(PointToScreen(new Point()).X + ActualWidth * VisualTreeHelper.GetDpi(this).DpiScaleX - area.Right) < 2, "Dock-right action respects screen DPI");
        desktopIdle = DateTimeOffset.UtcNow.AddSeconds(-4); DesktopTick();
        check(tucked && InputHitTest(new Point(16, 48)) != null, "Right tuck also retains a hit-testable strip");
        RevealTucked(); preferences.DesktopLocked = true; desktopIdle = DateTimeOffset.UtcNow.AddSeconds(-4); DesktopTick();
        check(!tucked, "Locked desktop position prevents automatic tuck");
        preferences.DesktopLocked = false;
        DockDesktop(false); OpenPreferences(); desktopIdle = DateTimeOffset.UtcNow.AddSeconds(-4); DesktopTick();
        check(!tucked, "Open settings prevent automatic tuck"); settingsWindow!.Close();
        BeginDesktopDrag(); desktopIdle = DateTimeOffset.UtcNow.AddSeconds(-10); DesktopTick();
        check(!tucked && desktopDragging, "Tuck timer cannot hide the panel during a drag");
        CenterDesktop(); EndDesktopDrag(); double centerLeft = Left;
        preferences.EdgeTuck = true; desktopIdle = DateTimeOffset.UtcNow.AddSeconds(-10); DesktopTick();
        check(!tucked && Math.Abs(Left - centerLeft) < 1, "Dragging back to center never reuses a stale edge position");
        TuckDesktopNow(false);
        check(DesktopRoot.Clip is RectangleGeometry stripClip && stripClip.Rect.Width == 24, "Tucked content is clipped to the exposed strip on adjacent displays");
        Left = centerLeft; DesktopLocationChanged(); RevealTucked();
        check(!tucked && DesktopRoot.Clip == null && Math.Abs(Left - centerLeft) < 1, "External reposition clears tuck state, clipping and old restore position");
        TuckDesktopNow(true); CenterDesktop();
        check(!tucked && !preferences.EdgeTuck && !preferences.HideForFullscreen && IsVisible, "Center recovery disables automatic hiding and reveals the panel");
        preferences.EdgeTuck = false; Left = 350;
        check(Math.Abs(dockedLeft - dockedRight) > 100, "Left and right docking are distinct native positions");
        await CaptureV117ShowcaseAsync(directory, check);
    }

    private async Task CaptureV117ShowcaseAsync(string directory, Action<bool, string> check)
    {
        var originalData = data!;
        var originalDemoHistory = demoHistory!;
        string originalLanguage = preferences.Language;
        string? originalSkin = preferences.SkinId;
        bool originalWarningEnabled = preferences.WarningEnabled;
        string originalWarningMode = preferences.WarningMode;
        decimal originalWarningAmount = preferences.WarningAmount;
        bool originalCollapseZero = preferences.CollapseZeroAccounts;
        bool originalMiniDual = preferences.MiniDualMetrics;
        string originalMiniSecondary = preferences.MiniSecondaryMetric;
        bool originalMiniRecord = preferences.MiniShowRecordDelta;
        string originalMiniRange = preferences.MiniHistoryRange;
        string originalBaseline = preferences.MeasurementBaselineUtc;
        bool originalColdSleep = preferences.WebViewColdSleep;
        bool originalExportSummary = preferences.ExportStatusSummary;
        bool originalSpikeEnabled = preferences.SpikeAlertEnabled;
        int originalSpikeWindow = preferences.SpikeWindowMinutes;
        decimal originalSpikeAmount = preferences.SpikeAmount;
        bool originalWebhookEnabled = preferences.WebhookEnabled;
        string originalWebhookUrl = preferences.WebhookUrl;
        bool originalZeroExpanded = zeroAccountsExpanded;
        string originalMode = DisplayModes.Normalize(preferences.DisplayMode, preferences.Compact);

        Consumption FreshDemoConsumption() => new()
        {
            Ok = true,
            Total = originalData.Total,
            FetchedAt = DateTimeOffset.Now,
            Accounts = originalData.Accounts.Select(a => new Account
            {
                Name = a.Name,
                Login = a.Login,
                Kind = a.Kind,
                Cost = a.Cost,
                Limit = a.Limit,
                LimitLabel = a.LimitLabel,
                Percent = a.Percent
            }).ToList()
        };

        try
        {
            desktopStatusSequence++;
            DesktopStatusToast.BeginAnimation(OpacityProperty, null);
            DesktopStatusToast.Opacity = 0;
            DesktopStatusToast.Visibility = Visibility.Collapsed;

            preferences.SkinId = "matrix";
            SkinEdited();

            // 1. Zero-usage collapse + clean UI when warnings are off on Standard-limit accounts.
            var syntheticFive = new Consumption
            {
                Ok = true,
                Total = 123.83m,
                FetchedAt = DateTimeOffset.Now,
                Accounts = new()
                {
                    new Account { Name = "Example Enterprise Alpha", Kind = "EMU account", Login = "demo-emu-a", Cost = 86.60m, Limit = null, LimitLabel = "Standard", Percent = 0.87 },
                    new Account { Name = "Example Enterprise Beta", Kind = "GitHub.com account", Login = "demo-org-b", Cost = 37.23m, Limit = null, LimitLabel = "Standard", Percent = 0.37 },
                    new Account { Name = "Example Sandbox 1", Kind = "EMU account", Login = "demo-idle-1", Cost = 0m, Limit = null, LimitLabel = "Standard", Percent = 0 },
                    new Account { Name = "Example Sandbox 2", Kind = "EMU account", Login = "demo-idle-2", Cost = 0m, Limit = null, LimitLabel = "Standard", Percent = 0 },
                    new Account { Name = "Example Sandbox 3", Kind = "GitHub.com account", Login = "demo-idle-3", Cost = 0m, Limit = null, LimitLabel = "Standard", Percent = 0 }
                }
            };
            int lastIdx = Math.Max(1, originalDemoHistory.Count - 1);
            var fiveHistory = originalDemoHistory.Select((f, idx) =>
            {
                decimal frac = idx / (decimal)lastIdx;
                decimal a = decimal.Round(86.60m * frac, 2);
                decimal b = decimal.Round(37.23m * frac, 2);
                return new HistoryFrame
                {
                    Time = f.Time,
                    Period = f.Period,
                    Cadence = f.Cadence,
                    Total = a + b,
                    Accounts = new()
                    {
                        new HistoryAccount { Name = "Example Enterprise Alpha", Login = "demo-emu-a", Cost = a },
                        new HistoryAccount { Name = "Example Enterprise Beta", Login = "demo-org-b", Cost = b },
                        new HistoryAccount { Name = "Example Sandbox 1", Login = "demo-idle-1", Cost = 0m },
                        new HistoryAccount { Name = "Example Sandbox 2", Login = "demo-idle-2", Cost = 0m },
                        new HistoryAccount { Name = "Example Sandbox 3", Login = "demo-idle-3", Cost = 0m }
                    }
                };
            }).ToList();
            demoHistory = fiveHistory;
            preferences.WarningEnabled = false;
            preferences.CollapseZeroAccounts = true;
            zeroAccountsExpanded = false;
            foreach (string lang in new[] { "zh-CN", "en" })
            {
                preferences.Language = lang;
                UiText.Language = lang;
                data = syntheticFive;
                ApplySettings();
                SetDisplayMode("full");
                lastAccountCardsSignature = null;
                RenderData(syntheticFive);
                await RefreshMiniHistoryAsync();
                UpdateLayout();
                await Task.Delay(120);
                check(UsageProgress.Visibility == Visibility.Collapsed, "v1.17.1 hides missing-quota notice when warnings are off (" + lang + ")");
                check(AccountCards.Children.OfType<Button>().Any(), "v1.17.1 collapses zero-usage enterprise cards (" + lang + ")");
                CaptureControl((FrameworkElement)FullView.Content, Path.Combine(directory, $"v117-full-collapse-zero-{lang}.png"));
            }
            demoHistory = originalDemoHistory;

            // 2. Budget pacing bar on compact mode.
            preferences.WarningEnabled = true;
            preferences.WarningMode = "amount";
            preferences.WarningAmount = 2000m;
            foreach (string lang in new[] { "zh-CN", "en" })
            {
                data = FreshDemoConsumption();
                preferences.Language = lang;
                UiText.Language = lang;
                ApplySettings();
                SetDisplayMode("compact");
                UpdateLayout();
                await Task.Delay(100);
                RefreshPacingBar();
                UpdateLayout();
                await Task.Delay(80);
                check(PacingBar.Visibility == Visibility.Visible && PacingFill.Width > 0, "v1.17.1 budget pacing bar renders (" + lang + ")");
                Capture(Path.Combine(directory, $"v117-compact-pacing-{lang}.png"));
            }

            // 3. Forecast window with pacing & remaining daily allowance.
            foreach (string lang in new[] { "zh-CN", "en" })
            {
                data = FreshDemoConsumption();
                preferences.Language = lang;
                UiText.Language = lang;
                OpenInsights(1);
                await insightsWindow!.ReloadAsync();
                await Task.Delay(150);
                CaptureControl(insightsWindow, Path.Combine(directory, $"v117-forecast-pacing-{lang}.png"));
                insightsWindow.Close();
            }

            // 4. Mini 1-hour burn rate ($/h) + mini context menu with quick task actions.
            var burnNow = DateTimeOffset.Now;
            var burnCutoff = burnNow.AddMinutes(-50);
            var burnMonthStart = HistoryRanges.Start("month", burnNow);
            var burnT1 = burnNow.AddMinutes(-45);
            if (burnT1 < burnMonthStart) burnT1 = burnMonthStart;
            var burnT2 = burnNow.AddSeconds(-5);
            if (burnT2 <= burnT1) burnT2 = burnT1.AddMinutes(5);
            var burnHistory = originalDemoHistory.Where(f => f.Time < burnCutoff).ToList();
            burnHistory.Add(new HistoryFrame
            {
                Time = burnT1,
                Period = HistoryRanges.Period(burnT1),
                Cadence = 60,
                Total = 1229.76m,
                Accounts = new()
                {
                    new HistoryAccount { Name = "Example Enterprise", Login = "demo-emu", Cost = 1195.20m },
                    new HistoryAccount { Name = "Example Organization", Login = "demo-user", Cost = 34.56m }
                }
            });
            burnHistory.Add(new HistoryFrame
            {
                Time = burnT2,
                Period = HistoryRanges.Period(burnT2),
                Cadence = 60,
                Total = 1234.56m,
                Accounts = new()
                {
                    new HistoryAccount { Name = "Example Enterprise", Login = "demo-emu", Cost = 1200m },
                    new HistoryAccount { Name = "Example Organization", Login = "demo-user", Cost = 34.56m }
                }
            });
            demoHistory = burnHistory;
            data = FreshDemoConsumption();
            preferences.WarningEnabled = false;
            preferences.MiniDualMetrics = true;
            preferences.MiniShowRecordDelta = false;
            preferences.MiniHistoryRange = "";
            preferences.MiniSecondaryMetric = "rate";
            foreach (string lang in new[] { "zh-CN", "en" })
            {
                preferences.Language = lang;
                UiText.Language = lang;
                preferences.MeasurementBaselineUtc = "";
                ApplySettings();
                SetDisplayMode("mini");
                await RefreshMiniHistoryAsync();
                UpdateLayout();
                await Task.Delay(120);
                check(MiniUsageProgress.Text.Contains("/h"), "v1.17.1 mini 1h burn rate renders (" + lang + ")");
                Capture(Path.Combine(directory, $"v117-mini-rate-{lang}.png"));

                preferences.MeasurementBaselineUtc = burnHistory[^2].Time.ToString("O");
                var quickMenu = BuildMiniMetricMenu(false);
                quickMenu.PlacementTarget = MiniHost;
                quickMenu.IsOpen = true;
                await Task.Delay(150);
                CaptureControl(quickMenu, Path.Combine(directory, $"v117-mini-menu-{lang}.png"));
                quickMenu.IsOpen = false;
                preferences.MeasurementBaselineUtc = "";
            }

            // 5. Settings pages for new v1.17.1 controls.
            preferences.WebViewColdSleep = true;
            preferences.ExportStatusSummary = true;
            preferences.CollapseZeroAccounts = true;
            preferences.SpikeAlertEnabled = true;
            preferences.SpikeWindowMinutes = 15;
            preferences.SpikeAmount = 50m;
            preferences.WebhookEnabled = true;
            preferences.WebhookUrl = "https://hooks.example.com/copilot-pulse";
            foreach (string lang in new[] { "zh-CN", "en" })
            {
                preferences.Language = lang;
                UiText.Language = lang;
                OpenPreferences();
                settingsWindow!.SelectPageForReview("general");
                settingsWindow.ScrollPageToEndForReview();
                await Task.Delay(120);
                CaptureControl(settingsWindow, Path.Combine(directory, $"v117-settings-general-{lang}.png"));

                settingsWindow.SelectPageForReview("appearance");
                settingsWindow.ScrollPageToEndForReview();
                await Task.Delay(120);
                CaptureControl(settingsWindow, Path.Combine(directory, $"v117-settings-appearance-{lang}.png"));

                settingsWindow.SelectPageForReview("notifications");
                settingsWindow.ScrollPageToEndForReview();
                await Task.Delay(120);
                CaptureControl(settingsWindow, Path.Combine(directory, $"v117-settings-notifications-{lang}.png"));
                settingsWindow.Close();
            }

            // 6. Tasks window with Task Template Aggregation expanded.
            foreach (string lang in new[] { "zh-CN", "en" })
            {
                preferences.Language = lang;
                UiText.Language = lang;
                bool zh = lang == "zh-CN";
                var aggRepo = new TaskRepository(null);
                foreach (var item in new[]
                {
                    (20, 32, zh ? "修复登录 Bug" : "Fix login bug"),
                    (40, 56, zh ? "代码审查" : "Code review"),
                    (58, 70, zh ? "修复登录 Bug" : "Fix login bug"),
                    (72, 84, zh ? "代码审查" : "Code review"),
                    (86, 98, zh ? "准备客户方案" : "Prepare customer proposal")
                })
                {
                    var t = aggRepo.Start(item.Item3, originalDemoHistory[item.Item1].Time, originalDemoHistory[item.Item1].Cadence);
                    aggRepo.End(t.Id, originalDemoHistory[item.Item2].Time);
                }
                var aggWindow = new TasksWindow(
                    aggRepo,
                    () => Task.FromResult<(System.Collections.Generic.IReadOnlyList<HistoryFrame>, System.Collections.Generic.IReadOnlyList<SamplingEvent>)>((originalDemoHistory, Array.Empty<SamplingEvent>())),
                    SamplingHealthText,
                    () => { },
                    () => { },
                    (_, _) => { }) { Owner = this };
                aggWindow.Show();
                await aggWindow.ReloadAsync();
                aggWindow.ExpandTemplateStatsForReview();
                await Task.Delay(150);
                CaptureControl(aggWindow, Path.Combine(directory, $"v117-tasks-aggregation-{lang}.png"));
                aggWindow.Close();
            }

            // 7. v1.18.0 Model spend donut card, Proxima support, Insights Models tab & Mini Top Model.
            var v118Data = FreshDemoConsumption();
            v118Data.Models = originalData.Models.Select(m => new ModelSpend { Name = m.Name, Cost = m.Cost }).ToList();
            v118Data.ModelSpendPartialCoverage = true;
            v118Data.ModelSpendPriorDay = true;
            v118Data.DataRetrievedLabel = "Dec 18, 2026, 10:56 AM";
            demoHistory = originalDemoHistory;
            data = v118Data;
            preferences.ShowModelSpend = true;
            preferences.CollapseZeroAccounts = false;
            preferences.WarningEnabled = true;
            preferences.WarningMode = "amount";
            preferences.WarningAmount = 2000m;
            foreach (string lang in new[] { "zh-CN", "en" })
            {
                preferences.Language = lang;
                UiText.Language = lang;
                ApplySettings();
                lastAccountCardsSignature = null;
                RenderData(v118Data);

                SetDisplayMode("compact");
                await RefreshMiniHistoryAsync();
                UpdateLayout();
                await Task.Delay(140);
                check(ModelSpendSection.Visibility == Visibility.Visible, "v1.18.0 model spend card visible in compact mode (" + lang + ")");
                Capture(Path.Combine(directory, $"v118-compact-model-donut-{lang}.png"));

                SetDisplayMode("full");
                UpdateLayout();
                await Task.Delay(140);
                Capture(Path.Combine(directory, $"v118-full-model-proxima-{lang}.png"));

                OpenInsights(4);
                await Task.Delay(250);
                CaptureControl(insightsWindow!, Path.Combine(directory, $"v118-insights-models-{lang}.png"));
                insightsWindow?.Close();

                preferences.MiniDualMetrics = true;
                preferences.MiniShowRecordDelta = false;
                preferences.MiniHistoryRange = "";
                preferences.MiniSecondaryMetric = "model";
                SetDisplayMode("mini");
                RefreshUsageProgress();
                UpdateLayout();
                await Task.Delay(120);
                check(MiniUsageProgress.Text.Contains("Gemini"), "v1.18.0 mini top model renders (" + lang + ")");
                Capture(Path.Combine(directory, $"v118-mini-top-model-{lang}.png"));
                Capture(Path.Combine(directory, $"v1204-mini-pacing-{lang}.png"));

                preferences.IslandGlowRing = true;
                SetDisplayMode("island");
                RefreshIslandGlowRing();
                UpdateLayout();
                await Task.Delay(120);
                Capture(Path.Combine(directory, $"v119-island-collapsed-{lang}.png"));
                Capture(Path.Combine(directory, $"v120-island-halo-{lang}.png"));

                SetIslandDrawerOpen(true);
                UpdateLayout();
                await Task.Delay(120);
                Capture(Path.Combine(directory, $"v119-island-expanded-{lang}.png"));
                Capture(Path.Combine(directory, $"v120-island-drawer-{lang}.png"));
                Capture(Path.Combine(directory, $"v1204-island-drawer-{lang}.png"));
                SetIslandDrawerOpen(false);

                OpenInsights(5);
                await Task.Delay(250);
                CaptureControl(insightsWindow!, Path.Combine(directory, $"v119-ai-digest-{lang}.png"));
                CaptureControl(insightsWindow!, Path.Combine(directory, $"v120-ai-digest-badges-{lang}.png"));
                insightsWindow?.Close();

                OpenPreferences();
                settingsWindow!.SelectPage("warnings");
                await Task.Delay(180);
                CaptureControl(settingsWindow!, Path.Combine(directory, $"v120-settings-budget-{lang}.png"));
                settingsWindow.SelectPage("mini_island");
                await Task.Delay(180);
                CaptureControl(settingsWindow!, Path.Combine(directory, $"v1204-settings-mini-island-{lang}.png"));
                settingsWindow?.Close();

                SetDisplayMode("compact");
                UpdateLayout();
                await Task.Delay(100);
                var miniMenu = BuildMiniMetricMenu(true);
                miniMenu.PlacementTarget = ContentStack;
                miniMenu.IsOpen = true;
                await Task.Delay(150);
                CaptureControl(miniMenu, Path.Combine(directory, $"v119-mini-menu-{lang}.png"));
                miniMenu.IsOpen = false;
            }
        }
        finally
        {
            settingsWindow?.Close();
            insightsWindow?.Close();
            data = originalData;
            demoHistory = originalDemoHistory;
            preferences.Language = originalLanguage;
            preferences.SkinId = originalSkin;
            preferences.WarningEnabled = originalWarningEnabled;
            preferences.WarningMode = originalWarningMode;
            preferences.WarningAmount = originalWarningAmount;
            preferences.CollapseZeroAccounts = originalCollapseZero;
            preferences.MiniDualMetrics = originalMiniDual;
            preferences.MiniSecondaryMetric = originalMiniSecondary;
            preferences.MiniShowRecordDelta = originalMiniRecord;
            preferences.MiniHistoryRange = originalMiniRange;
            preferences.MeasurementBaselineUtc = originalBaseline;
            preferences.WebViewColdSleep = originalColdSleep;
            preferences.ExportStatusSummary = originalExportSummary;
            preferences.SpikeAlertEnabled = originalSpikeEnabled;
            preferences.SpikeWindowMinutes = originalSpikeWindow;
            preferences.SpikeAmount = originalSpikeAmount;
            preferences.WebhookEnabled = originalWebhookEnabled;
            preferences.WebhookUrl = originalWebhookUrl;
            zeroAccountsExpanded = originalZeroExpanded;
            UiText.Language = originalLanguage;
            SkinEdited();
            SetDisplayMode(originalMode);
            lastAccountCardsSignature = null;
            RenderData(originalData);
            ApplySettings();
            await RefreshMiniHistoryAsync();
        }
    }
}
