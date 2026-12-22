using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace CopilotPulse;

public partial class MainWindow : Window
{
    private readonly Preferences preferences;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private SourceMonitor? monitor;
    private Forms.NotifyIcon? tray;
    private System.Drawing.Icon? trayIcon;
    private Consumption? data;
    private string status = "connecting";
    private DateTimeOffset nextRefresh;
    private bool paused, closing, monitorDeferred, zeroAccountsExpanded, modelSpendExpanded;
    private int failures;
    private string? lastAccountCardsSignature;
    private static readonly CultureInfo Us = CultureInfo.GetCultureInfo("en-US");

    public MainWindow()
    {
        InitializeComponent();
        if (RenderOptions.ProcessRenderMode == System.Windows.Interop.RenderMode.SoftwareOnly)
        {
            SurfaceShadow.Effect = null;
            SurfaceShadow.CacheMode = null;
            SurfaceShadow.Opacity = 0.28;
            SurfaceShadow.Margin = new Thickness(9, 11, 9, 8);
            IslandGlowHalo.Effect = null;
        }
        else
        {
            AccountCards.CacheMode = new BitmapCache();
        }
        Icon = BrandIcon.Window;
        BrandLogo.Source = BrandIcon.Window;
        MaxHeight = SystemParameters.WorkArea.Height;
        preferences = App.Demo || App.Smoke ? new Preferences() : Store.Read<Preferences>("preferences.json") ?? new Preferences();
        SettingsPolicy.Normalize(preferences);
        UiText.Language = preferences.Language;
        Topmost = preferences.Topmost;
        RefreshPinButtonVisual();
        if (App.StartSkin != null) preferences.SkinId = SkinTheme.Find(App.StartSkin).Id;
        if (preferences.SkinId == "matrix") DisplayArt.PrepareMatrix();
        MonthLabel.Text = DateTime.UtcNow.ToString("MMM yyyy", Us).ToUpperInvariant();
        Surface.SizeChanged += (_, _) => ApplyPhotoBackground();
        InitializeSkin();
        InitializeDisplayMode();
        UiText.Apply(this);
        Loaded += LoadedAsync;
        Deactivated += (_, _) => { if (Topmost && !closing && preferences.DisplayMode is "island" or "mini") Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(ReinforceTopmost)); };
        IsVisibleChanged += (_, _) => { if (IsVisible && !closing) UpdateTimestamp(); UpdateMainTimerInterval(); RefreshPacingBar(); RefreshIslandGlowRing(); };
        Closing += (_, _) =>
        {
            closing = true;
            if (OperatingSystem.IsWindows())
            {
                Microsoft.Win32.SystemEvents.SessionSwitch -= OnSessionSwitch;
                Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            }
            timer.Stop();
            StopAutomaticUpdates();
            settingsWindow?.Close();
            skinSaveTimer.Stop();
            historyWindow?.Close();
            recordingWindow?.Close();
            tasksWindow?.Close();
            insightsWindow?.Close(); diagnosticsWindow?.Close(); ReleaseHotkeys();
            if (history != null) history.Changed -= HistoryChanged;
            SavePreferences();
            monitor?.Dispose();
            DisplayArt.TrimCaches();
            tray?.Dispose();
            trayIcon?.Dispose();
        };
        LocationChanged += (_, _) => DesktopLocationChanged();
        if (OperatingSystem.IsWindows())
        {
            Microsoft.Win32.SystemEvents.SessionSwitch += OnSessionSwitch;
            Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
        }
    }

    private void OnSessionSwitch(object sender, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        if (e.Reason is Microsoft.Win32.SessionSwitchReason.SessionLock or Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect or Microsoft.Win32.SessionSwitchReason.RemoteDisconnect)
            PlatformRuntime.SetSessionLocked(true);
        else if (e.Reason is Microsoft.Win32.SessionSwitchReason.SessionUnlock or Microsoft.Win32.SessionSwitchReason.ConsoleConnect or Microsoft.Win32.SessionSwitchReason.RemoteConnect)
            HandleSessionResume();
    }

    private void OnPowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        if (e.Mode == Microsoft.Win32.PowerModes.Suspend)
            PlatformRuntime.SetSessionLocked(true);
        else if (e.Mode == Microsoft.Win32.PowerModes.Resume)
            HandleSessionResume();
    }

    private void HandleSessionResume()
    {
        PlatformRuntime.SetSessionLocked(false);
        if (!closing && !Dispatcher.HasShutdownStarted)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (closing || paused || App.Demo || App.Smoke) return;
                samplingWatchStarted = DateTimeOffset.UtcNow;
                nextRefresh = DateTimeOffset.Now.AddSeconds(3);
                UpdateMainTimerInterval();
            }));
        }
    }

    internal void ActivateFromSecondInstance()
    {
        if (closing) return;
        RevealTucked();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Show();
        Activate();
    }

    private async void LoadedAsync(object sender, RoutedEventArgs e)
    {
        App.TraceStartup("window loaded");
        PlaceOnScreen();
        InitializeHistory();
        App.TraceStartup("history initialized");
        InitializeOperations();
        InitializeWorkspace();
        App.TraceStartup("workspace initialized");
        if(App.MiniAtStartup || App.StartSkin != null) SavePreferences();
        if (App.Demo)
        {
            DemoBadge.Visibility = Visibility.Visible;
            RenderData(new Consumption
            {
                Ok = true, Total = 1234.56m, FetchedAt = DateTimeOffset.Now,
                Accounts = new() {
                    new Account { Name = "Example Enterprise", Kind = "EMU account", Login = "demo-emu", Cost = 1200m, Limit = 100000, Percent = 1.20 },
                    new Account { Name = "Example Organization", Kind = "GitHub.com account", Login = "demo-user", Cost = 34.56m, Limit = 100000, Percent = 0.03 },
                    new Account { Name = "example.ghe.com", Kind = "Proxima account", Stamp = "Shared Proxima stamp", Login = "demo-proxima", Cost = 0m, Limit = 10000, Percent = 0.00 }
                },
                Models = new()
                {
                    new ModelSpend { Name = "Gemini", Cost = 682.10m },
                    new ModelSpend { Name = "MAI Code", Cost = 294.40m },
                    new ModelSpend { Name = "Avocet", Cost = 112.80m },
                    new ModelSpend { Name = "Sol", Cost = 48.20m },
                    new ModelSpend { Name = "Other", Cost = 16.50m }
                },
                ModelSpendPartialCoverage = true,
                ModelSpendPriorDay = true,
                DataRetrievedLabel = "Demo T-1"
            });
            SetStatus("demo");
#if ENABLE_REVIEW_HARNESS
            if (App.WorkspaceReviewPath != null) { await ReviewWorkspaceAsync(App.WorkspaceReviewPath); Close(); return; }
            if (App.AppearanceReviewPath != null) { await ReviewAppearanceAsync(App.AppearanceReviewPath); Close(); return; }
            if (App.TasksReviewPath != null) { await ReviewTasksAsync(App.TasksReviewPath); Close(); return; }
#endif
            if (App.UpdateReviewInstaller != null)
            {
                string setup = App.UpdateReviewInstaller;
                string digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(setup)));
                var reviewRelease = new UpdateRelease(UpdatePolicy.Current, "v" + UpdatePolicy.Current, preferences.UpdateRepository, Path.GetFileName(setup), "", digest);
                await UpdateHandoff.LaunchAsync(setup, reviewRelease, new[] { "--demo", "--capture", Path.Combine(Path.GetDirectoryName(setup)!, "restarted.png") });
                Application.Current.Shutdown(); return;
            }
#if ENABLE_REVIEW_HARNESS
            if(App.SettingsReviewPath != null) { await ReviewSettingsAsync(App.SettingsReviewPath); Close(); return; }
            if(App.MiniReviewPath != null) { await ReviewMiniAsync(App.MiniReviewPath); Close(); return; }
            if (App.SkinReviewPath != null) { await ReviewSkinsAsync(App.SkinReviewPath); Close(); return; }
            if (App.HistoryReviewPath != null) { await ReviewHistoryAsync(App.HistoryReviewPath); Close(); return; }
            if (App.MenuReviewPath != null) { await ReviewMenusAsync(App.MenuReviewPath); Close(); return; }
#endif
            if (App.CapturePath != null) { await Task.Delay(400); Capture(App.CapturePath); Close(); }
            return;
        }
        if (!App.Smoke) CreateTray();
        if (!App.Smoke)
        {
            var cached = Store.Read<Consumption>("consumption.json");
            if (cached?.Ok == true && cached.Accounts.Count > 0) { RecordHistory(cached); RenderData(cached); SetStatus("cached"); }
        }
        monitor = new SourceMonitor();
        monitor.ColdSleepEnabled = preferences.WebViewColdSleep;
        monitor.Received += d => { if (closing) return; RecordHistory(d); RenderData(d); AdvanceTaskSettlement(d.FetchedAt); EvaluateWarning(true); if (!App.Smoke) Store.Write("consumption.json", d); };
        monitor.Status += s => { if (!closing) { RecordSamplingEvent(s); SetStatus(s); } };
        nextRefresh = DateTimeOffset.Now.AddSeconds(preferences.RefreshSeconds);
        timer.Tick += Tick;
        timer.Start();
        StartAutomaticUpdates();
        monitorDeferred = !UsesEmbeddedBrowser();
        if (!monitorDeferred) await monitor.InitializeAsync();
        else SetStatus(data == null ? "login" : "cached");
        if (closing || monitor == null) return;
        if (!App.Smoke && !preferences.SetupGuideShown && data == null) { preferences.SetupGuideShown = true; SavePreferences(); OpenInsights(2); }
        if (App.OpenLogin) await EnsureMonitorAsync(true);
        if (App.HistoryAtStartup && !App.Smoke) OpenHistory(this, new RoutedEventArgs());
        if (App.SkinsAtStartup && !App.Smoke) OpenSkins(this, new RoutedEventArgs());
        if (App.Smoke)
        {
            if (App.SsoCheck) for (int n = 0; n < 40 && status != "live" && !closing; n++) await Task.Delay(500);
            if (closing) return;
            var diagnostics = await monitor.GetDiagnosticsAsync();
            if (closing) return;
            File.WriteAllText("smoke-result.json", JsonSerializer.Serialize(new { status, hasData = data != null, accountCount = data?.Accounts.Count ?? 0, ssoEnabled = true, freshProfile = App.SsoCheck, diagnostics }));
            if (App.CapturePath != null) { await Task.Delay(300); if (closing) return; Capture(App.CapturePath); }
            Close();
        }
    }

    private void PlaceOnScreen()
    {
        string mode = DisplayModes.Normalize(preferences.DisplayMode, preferences.Compact);
        if (mode == "island")
        {
            PositionIslandAtTop(!HasSavedPosition(preferences.IslandLeft, preferences.IslandTop));
            ReinforceTopmost();
            return;
        }
        double targetX = mode == "mini" && HasSavedPosition(preferences.MiniLeft, preferences.MiniTop) ? preferences.MiniLeft : preferences.Left;
        double targetY = mode == "mini" && HasSavedPosition(preferences.MiniLeft, preferences.MiniTop) ? preferences.MiniTop : preferences.Top;
        bool saved = HasSavedPosition(targetX, targetY);
        var monitors = System.Windows.Forms.Screen.AllScreens;
        var dpi = VisualTreeHelper.GetDpi(this);
        var monitor = saved ? monitors.FirstOrDefault(m => targetX * dpi.DpiScaleX >= m.WorkingArea.Left - ActualWidth * dpi.DpiScaleX + 60 && targetX * dpi.DpiScaleX < m.WorkingArea.Right - 50 && targetY * dpi.DpiScaleY >= m.WorkingArea.Top && targetY * dpi.DpiScaleY < m.WorkingArea.Bottom - 50) : null;
        if (monitor != null) { automaticMove = true; Left = targetX; Top = targetY; automaticMove = false; }
        else { var area = SystemParameters.WorkArea; automaticMove = true; Left = area.Right - ActualWidth - 24; Top = area.Top + 64; automaticMove = false; }
        KeepOnCurrentScreen();
        ReinforceTopmost();
    }

    private static SolidColorBrush Brush(string color) => SkinTheme.Resolve(color);
    private static TextBlock Text(string text, double size, string color, bool bold = false) => new() { Text = text, FontSize = size, Foreground = Brush(color), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
    private static string Money(decimal value) => SkinTheme.Settings.HideAmounts ? "••••" : value.ToString("C2", Us);

    private static string BuildAccountSignature(Consumption received, Preferences prefs, bool zeroExpanded, bool modelExpanded)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(received.Total.ToString(CultureInfo.InvariantCulture)).Append('|')
            .Append(prefs.HideAmounts).Append('|')
            .Append(SkinTheme.Current.Id).Append('|')
            .Append(prefs.PhotoBackground).Append('|')
            .Append(prefs.NumberFont).Append('|')
            .Append(UiText.Language).Append('|')
            .Append(prefs.CollapseZeroAccounts).Append('|')
            .Append(zeroExpanded).Append('|')
            .Append(prefs.ShowModelSpend).Append('|')
            .Append(modelExpanded).Append('|')
            .Append(ModelSpendAnalytics.Signature(received.Models)).Append('|')
            .Append(received.ModelSpendPartialCoverage).Append('|')
            .Append(received.ModelSpendPriorDay);
        foreach (var a in received.Accounts)
        {
            sb.Append(';').Append(a.Name).Append('|').Append(a.Login).Append('|').Append(a.Kind).Append('|').Append(a.Stamp).Append('|')
                .Append(a.Cost.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(a.Limit?.ToString(CultureInfo.InvariantCulture) ?? "").Append('|')
                .Append(a.LimitLabel).Append('|').Append(a.Percent.ToString("R", CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    private void RenderData(Consumption received)
    {
        if (data == null || data.Total != received.Total) lastAmountChange = DateTimeOffset.UtcNow;
        data = received;
        RefreshNumericState();
        AccountsLabel.Text = UiText.T($"{data.Accounts.Count} 个企业账户", $"{data.Accounts.Count} enterprise accounts");
        MonthLabel.Text = data.FetchedAt.UtcDateTime.ToString("MMM yyyy", Us).ToUpperInvariant();
        EmptyState.Visibility = Visibility.Collapsed;
        string signature = BuildAccountSignature(data, preferences, zeroAccountsExpanded, modelSpendExpanded);
        if (!string.Equals(signature, lastAccountCardsSignature, StringComparison.Ordinal))
        {
            lastAccountCardsSignature = signature;
            AccountCards.Children.Clear();
            RenderModelSpendSection(data);
            var ordered = data.Accounts.OrderByDescending(a => a.Cost).ToArray();
            var positive = ordered.Where(a => a.Cost > 0m).ToArray();
            var zero = ordered.Where(a => a.Cost <= 0m).ToArray();
            if (preferences.CollapseZeroAccounts && positive.Length > 0 && zero.Length > 0)
            {
                for (int i = 0; i < positive.Length; i++) AccountCards.Children.Add(CreateCard(positive[i], i));
                string zeroMoney = Money(0m);
                string toggleText = zeroAccountsExpanded
                    ? UiText.T($"收起 {zero.Length} 个零用量账户 · {zeroMoney} ▴", $"Hide {zero.Length} zero-usage accounts · {zeroMoney} ▴")
                    : UiText.T($"展开其余 {zero.Length} 个零用量账户 · {zeroMoney} ▾", $"Show {zero.Length} zero-usage accounts · {zeroMoney} ▾");
                var toggle = new Button
                {
                    Content = toggleText,
                    Style = (Style)FindResource("GlassButtonStyle"),
                    FontSize = 10,
                    Padding = new Thickness(10, 6, 10, 6),
                    Margin = new Thickness(0, 0, 0, zeroAccountsExpanded ? 10 : 0),
                    HorizontalContentAlignment = HorizontalAlignment.Center
                };
                toggle.Click += (_, _) =>
                {
                    zeroAccountsExpanded = !zeroAccountsExpanded;
                    lastAccountCardsSignature = null;
                    if (data != null) RenderData(data);
                };
                AccountCards.Children.Add(toggle);
                if (zeroAccountsExpanded)
                {
                    for (int i = 0; i < zero.Length; i++) AccountCards.Children.Add(CreateCard(zero[i], positive.Length + i));
                }
            }
            else
            {
                for (int i = 0; i < ordered.Length; i++) AccountCards.Children.Add(CreateCard(ordered[i], i));
            }
            UiText.Apply(this);
        }
        EvaluateWarning(false);
        RefreshUpdateBadge();
        UpdateTimestamp();
        ExportStatusSummaryIfEnabled();
    }

    private void RenderModelSpendSection(Consumption received)
    {
        ModelSpendSection.Children.Clear();
        var summary = preferences.ShowModelSpend ? ModelSpendAnalytics.Summarize(received) : null;
        if (summary == null)
        {
            ModelSpendSection.Visibility = Visibility.Collapsed;
            return;
        }
        ModelSpendSection.Visibility = Visibility.Visible;

        var cardContent = new StackPanel();
        var topRow = new Grid();
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var cardTitle = new TextBlock { Text = UiText.T("模型构成", "Model breakdown"), FontSize = 11, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        cardTitle.SetResourceReference(TextBlock.ForegroundProperty, "SkinAccent");
        titleStack.Children.Add(cardTitle);

        string tagText = summary.PriorDay
            ? (summary.PartialCoverage ? UiText.T("T-1 · 部分覆盖", "T-1 · Partial") : UiText.T("T-1", "T-1"))
            : (summary.PartialCoverage ? UiText.T("部分覆盖", "Partial") : UiText.T("归因", "Attributed"));
        var tagLabel = new TextBlock { Text = tagText, FontSize = 8.5, FontWeight = FontWeights.SemiBold };
        tagLabel.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
        var tagBadge = new Border
        {
            CornerRadius = new CornerRadius(5),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = tagLabel,
            ToolTip = UiText.T("基于前一日统计且为部分覆盖，合计通常低于实时本月总额。", "Based on prior-day partial coverage; attributed sum is usually below the live MTD total.")
        };
        tagBadge.SetResourceReference(Border.BackgroundProperty, "SkinPanel");
        tagBadge.SetResourceReference(Border.BorderBrushProperty, "SkinEdge");
        titleStack.Children.Add(tagBadge);
        topRow.Children.Add(titleStack);

        var linksPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(linksPanel, 1);
        var detailsBtn = new Button
        {
            Content = UiText.T("详情 ↗", "Details ↗"),
            Style = (Style)FindResource("GlassButtonStyle"),
            FontSize = 9,
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(0, 0, 4, 0),
            ToolTip = UiText.T("打开模型分布环形图与日变化", "Open model donut chart and daily delta")
        };
        detailsBtn.Click += (_, _) => OpenInsights(4);
        var webBtn = new Button
        {
            Content = "AI Spend ↗",
            Style = (Style)FindResource("GlassButtonStyle"),
            FontSize = 9,
            Padding = new Thickness(6, 2, 6, 2),
            ToolTip = UiText.T("在浏览器打开 My AI Spend", "Open My AI Spend in browser")
        };
        webBtn.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(ModelSpendAnalytics.MyAiSpendUrl) { UseShellExecute = true }); } catch (Exception) { } };
        linksPanel.Children.Add(detailsBtn);
        linksPanel.Children.Add(webBtn);
        topRow.Children.Add(linksPanel);
        cardContent.Children.Add(topRow);

        var bodyGrid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var donut = new ModelDonutChart
        {
            Width = 96,
            Height = 96,
            Margin = new Thickness(0, 0, 14, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand
        };
        donut.SetData(summary, preferences.HideAmounts);
        donut.Clicked += () => OpenInsights(4);
        bodyGrid.Children.Add(donut);

        var legendPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(legendPanel, 1);

        int defaultLimit = summary.Items.Count <= 5 ? summary.Items.Count : 4;
        int visibleCount = modelSpendExpanded ? summary.Items.Count : defaultLimit;
        var numberFont = new FontFamily(SettingsPolicy.ResolveFont("Segoe UI", preferences));
        for (int i = 0; i < visibleCount; i++)
        {
            var item = summary.Items[i];
            var row = new Grid { Margin = new Thickness(0, 0, 0, i == visibleCount - 1 ? 0 : 4.5) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var dot = new Border
            {
                Width = 6,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = Brush(item.ColorHex),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            var name = new TextBlock
            {
                Text = item.Name,
                FontSize = 10.5,
                FontWeight = i == 0 ? FontWeights.SemiBold : FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            name.SetResourceReference(TextBlock.ForegroundProperty, "SkinText");
            Grid.SetColumn(name, 1);

            var share = new TextBlock
            {
                Text = $"{item.SharePercent:0.0}%",
                FontSize = 9.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 8, 0)
            };
            share.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
            Grid.SetColumn(share, 2);

            var cost = new TextBlock
            {
                Text = Money(item.Cost),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                FontFamily = numberFont,
                VerticalAlignment = VerticalAlignment.Center
            };
            cost.SetResourceReference(TextBlock.ForegroundProperty, "SkinText");
            Grid.SetColumn(cost, 3);

            row.Children.Add(dot);
            row.Children.Add(name);
            row.Children.Add(share);
            row.Children.Add(cost);
            legendPanel.Children.Add(row);
        }

        if (summary.Items.Count > 5)
        {
            int hidden = summary.Items.Count - 4;
            var toggle = new Button
            {
                Content = modelSpendExpanded
                    ? UiText.T("收起 ▴", "Hide ▴")
                    : UiText.T($"其余 {hidden} 项 ▾", $"+{hidden} more ▾"),
                Style = (Style)FindResource("GlassButtonStyle"),
                FontSize = 9.5,
                Padding = new Thickness(6, 3, 6, 3),
                Margin = new Thickness(0, 6, 0, 0),
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            toggle.Click += (_, _) =>
            {
                modelSpendExpanded = !modelSpendExpanded;
                lastAccountCardsSignature = null;
                if (data != null) RenderData(data);
            };
            legendPanel.Children.Add(toggle);
        }

        bodyGrid.Children.Add(legendPanel);
        cardContent.Children.Add(bodyGrid);

        string coverageText = summary.CoveragePercent.HasValue ? $"{summary.CoveragePercent.Value:0.0}%" : "—";
        var footer = new TextBlock
        {
            Text = UiText.T($"前日已归因 {Money(summary.AttributedTotal)}（占实时总额 {coverageText}）",
                            $"Prior-day attributed {Money(summary.AttributedTotal)} ({coverageText} of live total)"),
            FontSize = 9.5,
            Margin = new Thickness(0, 9, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        footer.SetResourceReference(TextBlock.ForegroundProperty, "SkinFaint");
        cardContent.Children.Add(footer);

        var card = new Border
        {
            Child = cardContent,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(SkinTheme.Current.Id == "matrix" ? 10 : 14),
            Padding = new Thickness(14, 12, 14, 11),
            Margin = new Thickness(0, 10, 0, 0)
        };
        card.SetResourceReference(Border.BackgroundProperty, "SkinChart");
        card.SetResourceReference(Border.BorderBrushProperty, "SkinEdge");
        ModelSpendSection.Children.Add(card);
    }

    private UIElement CreateCard(Account account, int index)
    {
        bool isProxima = account.Kind.StartsWith("Proxima", StringComparison.OrdinalIgnoreCase);
        bool isEmu = account.Kind.StartsWith("EMU", StringComparison.OrdinalIgnoreCase);
        string accent = isProxima ? "#B197FC" : index % 2 == 0 ? "#78B6FF" : "#68DAC8";
        string badgeBg = isProxima ? "#2D2448" : index % 2 == 0 ? "#223B5B" : "#193F40";
        string badgeText = isEmu ? "EMU" : isProxima ? "PROXIMA" : "GITHUB.COM";
        var content = new StackPanel();
        var title = new Grid();
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var name = Text(account.Name, 13, "#E0E9F8", true);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.ToolTip = account.Name;
        name.Margin = new Thickness(0, 0, 6, 0);
        var badge = new Border { Background = Brush(badgeBg), CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 3, 6, 3), Child = Text(badgeText, 8, accent, true) };
        Grid.SetColumn(badge, 1);
        title.Children.Add(name); title.Children.Add(badge); content.Children.Add(title);
        string loginText = string.IsNullOrWhiteSpace(account.Stamp) ? account.Login : $"{account.Login} · {account.Stamp}";
        var login = Text(loginText, 10, "#738BAE"); login.FontFamily = new FontFamily("Cascadia Mono, Consolas"); login.TextTrimming = TextTrimming.CharacterEllipsis; login.ToolTip = loginText; login.Margin = new Thickness(0, 5, 0, 14); content.Children.Add(login);
        var amountRow = new Grid();
        amountRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        amountRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var amount = Text(Money(account.Cost), 21, "#EAF1FD", true);
        amount.FontFamily = new FontFamily(SettingsPolicy.ResolveFont("Segoe UI", preferences));
        var amountBox = new Viewbox { Height = 28, HorizontalAlignment = HorizontalAlignment.Left, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Child = amount, Margin = new Thickness(0, 0, 8, 0) };
        amountRow.Children.Add(amountBox);
        decimal? quotaPercent = SettingsPolicy.QuotaPercent(account);
        var pct = Text(quotaPercent.HasValue ? quotaPercent.Value.ToString("0.00", Us) + "%" : "—", 13, accent, true); pct.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(pct, 1); amountRow.Children.Add(pct); content.Children.Add(amountRow);
        var rail = new Border { Background = Brush("#2B3950"), Height = 4, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 10, 0, 10), ClipToBounds = true };
        var fill = new Border { Background = Brush(accent), CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left };
        rail.Child = fill;
        rail.SizeChanged += (_, _) => fill.Width = Math.Clamp((double)(quotaPercent ?? 0) / 100.0, 0, 1) * rail.ActualWidth;
        rail.ToolTip = quotaPercent.HasValue ? UiText.T($"已使用 {quotaPercent:0.00}%", $"Used {quotaPercent:0.00}%") : UiText.T("页面未提供具体限额，无法计算配额百分比。", "No numeric quota is available.");
        content.Children.Add(rail);
        var limit = new Grid();
        limit.Children.Add(Text("MONTHLY LIMIT", 8, "#617A9D", true));
        var limitAmount = Text(account.Limit is decimal numericLimit ? Money(numericLimit) : account.LimitLabel, 10, "#8EA6C7");
        if (account.Limit == null) limitAmount.ToolTip = "页面显示的限额方案：" + account.LimitLabel + "。页面未提供具体美元限额。";
        limitAmount.HorizontalAlignment = HorizontalAlignment.Right; limit.Children.Add(limitAmount); content.Children.Add(limit);
        string cardBg = isProxima ? (preferences.PhotoBackground ? "#D21D1A34" : "#1D1A34") : index % 2 == 0 ? (preferences.PhotoBackground ? "#D4152338" : "#152338") : (preferences.PhotoBackground ? "#D0132630" : "#132630");
        string cardBorder = isProxima ? "#3D3263" : index % 2 == 0 ? "#2B3E59" : "#264348";
        return new Border { Child = content, Background = Brush(cardBg), BorderBrush = Brush(cardBorder), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(SkinTheme.Current.Id == "matrix" ? 9 : 14), Padding = new Thickness(15, 14, 15, 13), Margin = new Thickness(0, 0, 0, 10) };
    }

    private void SetStatus(string value)
    {
        status = value;
        if (!App.Demo && !App.Smoke) Store.Write("connection.json", new { status, checkedAt = DateTimeOffset.Now, hasData = data != null });
        RefreshButton.IsEnabled = value != "syncing";
        bool good = value == "live";
        if (good) failures = 0;
        else if (value is "network" or "layout") failures++;
        int delay = value is "network" or "layout" ? Math.Min(900, Math.Max(60, preferences.RefreshSeconds) * (1 << Math.Min(failures - 1, 4))) : preferences.RefreshSeconds;
        if (value != "syncing") nextRefresh = DateTimeOffset.Now.AddSeconds(delay);
        StatusDot.Fill = Brush(good ? "#66D9B8" : value == "syncing" ? "#79B8F7" : "#C7A370");
        StatusLabel.Text = value switch
        {
            "live" => $"已同步 · {preferences.RefreshSeconds} 秒自动刷新", "syncing" => "正在同步…", "login" => "需要 Microsoft 登录",
            "network" => "连接失败 · 等待重试", "layout" => "页面数据未就绪", "runtime" => "WebView2 无法启动",
            "cached" => "上次保存的数据", "demo" => "示例预览", _ => "正在连接"
        };
        string notice = value switch
        {
            "login" => "点击右下角 ↗ 打开页面，完成 Microsoft 登录后自动同步。",
            "network" => "暂时无法刷新，请检查网络或 VPN。稍后自动重试。",
            "layout" => "未能完整读取用量。请打开原页面，确认 Consumption 标签已加载。",
            "runtime" => "请安装或修复 Microsoft Edge WebView2 Runtime，然后重启。",
            _ => ""
        };
        if (data != null && value is "login" or "network" or "layout" or "cached") notice = (notice + " 当前显示上次成功同步的数据。").Trim();
        AlertText.Text = notice;
        AlertBox.Visibility = notice.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        UiText.Apply(this);
        RefreshUpdateBadge();
        UpdateTimestamp();
        UpdateMainTimerInterval();
    }

    private void UpdateMainTimerInterval()
    {
        if (closing) return;
        TimeSpan next;
        if (IsVisible && !tucked && !PlatformRuntime.SessionLocked && preferences.DisplayMode != "mini" && status == "live" && !paused && data != null)
        {
            next = TimeSpan.FromSeconds(1);
        }
        else
        {
            double untilRefresh = !PlatformRuntime.SessionLocked && !paused && status != "syncing" ? (nextRefresh - DateTimeOffset.Now).TotalSeconds : 5;
            int seconds = (int)Math.Clamp(Math.Ceiling(Math.Max(1, untilRefresh)), 1, 5);
            next = TimeSpan.FromSeconds(seconds);
        }
        if (timer.Interval != next) timer.Interval = next;
    }

    private void UpdateTimestamp()
    {
        UpdateTrayTooltip();
        RefreshSamplingHealth();
        RefreshNumericState();
        string text;
        if (data == null) text = "尚未同步";
        else
        {
            string time = data.FetchedAt.ToLocalTime().ToString(data.FetchedAt.LocalDateTime.Date == DateTime.Now.Date ? "HH:mm:ss" : "MM/dd HH:mm", Us);
            text = App.Demo ? "虚构示例 · 自动刷新未连接" : $"更新于 {time}";
            if (status == "live" && !paused) text += $" · {Math.Max(0, (int)(nextRefresh - DateTimeOffset.Now).TotalSeconds)}s";
            if (paused) text += " · 自动刷新已暂停";
        }
        text = UiText.Translate(text);
        if (!string.Equals(UpdateLabel.Text, text, StringComparison.Ordinal)) UpdateLabel.Text = text;
    }

    private async void Tick(object? sender, EventArgs e)
    {
        CheckSystemZone();
        ApplyScheduledSkinIfNeeded();
        if (Topmost && preferences.DisplayMode is "island" or "mini") ReinforceTopmost();
        AdvanceTaskSettlement();
        _ = RefreshArchivesAsync();
        EvaluateReminders();
        UpdateTimestamp();
        if (!closing && DateTimeOffset.Now - miniHistoryUpdated >= TimeSpan.FromMinutes(1)) { miniHistoryUpdated = DateTimeOffset.Now; await RefreshMiniHistoryAsync(); }
        if (PlatformRuntime.SessionLocked || paused || status == "syncing" || DateTimeOffset.Now < nextRefresh || closing) { UpdateMainTimerInterval(); return; }
        nextRefresh = DateTimeOffset.Now.AddSeconds(preferences.RefreshSeconds);
        UpdateMainTimerInterval();
        if (monitor != null && !monitorDeferred)
        {
            try { await monitor.RefreshAsync(); }
            catch (Exception ex) { ErrorLogPolicy.TryAppend(App.DataDirectory, "tick", ex); SetStatus("network"); }
        }
        UpdateMainTimerInterval();
    }

    private async Task EnsureMonitorAsync(bool showLogin)
    {
        if (monitor == null || closing) return;
        if (!UsesEmbeddedBrowser())
        {
            if (showLogin) OpenSourceExternally();
            SetStatus(data == null ? "login" : "cached");
            return;
        }
        if (monitorDeferred)
        {
            monitorDeferred = false;
            await monitor.InitializeAsync(showLogin);
        }
        else if (showLogin) monitor.ShowLogin();
        else await monitor.RefreshAsync(manual: true);
    }

    private static bool UsesEmbeddedBrowser() =>
        !string.Equals(Environment.GetEnvironmentVariable("COPILOTPULSE_DISABLE_WEBVIEW"), "1", StringComparison.Ordinal);

    private static void OpenSourceExternally()
    {
        try { Process.Start(new ProcessStartInfo(SourceMonitor.Target) { UseShellExecute = true }); }
        catch (Exception) { }
    }

    private async void RefreshNow(object sender, RoutedEventArgs e) { if (!App.Demo) await EnsureMonitorAsync(false); }
    private async void OpenSource(object sender, RoutedEventArgs e) { if (!App.Demo) await EnsureMonitorAsync(true); }
    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (preferences.DesktopLocked || e.Handled || e.LeftButton != MouseButtonState.Pressed || !WindowDrag.CanDrag(e.OriginalSource as DependencyObject)) return;
        BeginDesktopDrag();
        try { WindowDrag.TryMove(this, e); }
        finally { EndDesktopDrag(); }
    }
    internal const string PinnedIconData = "M8,2 L16,2 M10,2 L10,9 L6,13 L18,13 L14,9 L14,2 M12,13 L12,22 M7,21 L17,21";
    internal const string UnpinnedIconData = "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 M8.5,8.5 L15.5,15.5 M15.5,8.5 L8.5,15.5";

    private void RefreshPinButtonVisual()
    {
        if (!IsInitialized) return;
        PinButton.Foreground = Brush(Topmost ? SkinTheme.Current.Accent : SkinTheme.Current.Faint);
        PinIconPath.Data = Geometry.Parse(Topmost ? PinnedIconData : UnpinnedIconData);
        PinButton.ToolTip = Topmost
            ? UiText.T("已置顶 · 点击取消置顶", "Pinned on top · click to unpin")
            : UiText.T("未置顶 · 点击置顶到最上层", "Not pinned · click to pin on top");
    }

    private void TogglePin(object sender, RoutedEventArgs e) { Topmost = !Topmost; preferences.Topmost = Topmost; RefreshPinButtonVisual(); UpdateTaskbarProgress(); SavePreferences(); }
    private void HideToTray(object sender, RoutedEventArgs e) { if (tray == null) Close(); else Hide(); }
    private void SavePreferences() { if (!App.Demo && !App.Smoke) Store.Write("preferences.json", preferences); }

    private ContextMenu BuildSettingsMenu()
    {
        var menu = new ContextMenu();
        MenuItem Group(string zh, string en) { var item = new MenuItem { Header = UiText.T(zh, en) }; menu.Items.Add(item); return item; }
        MenuItem ActionItem(ItemCollection items, string zh, string en, Action action)
        { var item = new MenuItem { Header = UiText.T(zh, en) }; item.Click += (_, _) => action(); items.Add(item); return item; }
        ActionItem(menu.Items, "设置…", "Settings…", OpenPreferences);
        var display = Group("显示与模式", "Display & mode");
        display.Items.Add(BuildDisplayModeMenu());
        display.Items.Add(BuildSkinMenu());
        var motion = ActionItem(display.Items, "动态效果（光圈 / 流光 / 背景）", "Motion effects (glow / shimmer / rain)", () =>
        {
            preferences.ReduceMotion = !preferences.ReduceMotion;
            RefreshDisplayEffects();
            RefreshPacingBar();
            RefreshIslandGlowRing();
            SavePreferences();
        });
        motion.IsCheckable = true; motion.IsChecked = !preferences.ReduceMotion;
        var privacy = ActionItem(display.Items, "隐藏金额", "Hide amounts", ToggleAmountPrivacy); privacy.IsCheckable = true; privacy.IsChecked = preferences.HideAmounts;
        string taskbarLabel = preferences.TaskbarProgressMode switch { "always" => UiText.T("始终显示", "Always"), "off" => UiText.T("关闭", "Off"), _ => UiText.T("仅主面板", "Main only") };
        var taskbar = new MenuItem { Header = $"{UiText.T("任务栏进度条", "Taskbar progress")}：{taskbarLabel}" };
        foreach (var (key, zh, en) in new[] { ("auto", "仅主面板（默认）", "Main panel only (default)"), ("always", "始终显示", "Always show"), ("off", "关闭", "Off") })
        {
            var opt = ActionItem(taskbar.Items, zh, en, () =>
            {
                preferences.TaskbarProgressMode = key;
                preferences.ShowInTaskbarWithProgress = key != "off";
                UpdateTaskbarProgress();
                SavePreferences();
            });
            opt.IsCheckable = true;
            opt.IsChecked = preferences.TaskbarProgressMode == key;
        }
        display.Items.Add(taskbar);
        var pin = new MenuItem { Header = UiText.T("始终置顶", "Always on top"), IsCheckable = true, IsChecked = Topmost }; pin.Click += TogglePin; display.Items.Add(pin);
        var desktop = Group("桌面与收纳", "Desktop & tuck");
        ActionItem(desktop.Items, "靠左并收纳", "Tuck left", () => TuckDesktopNow(false));
        ActionItem(desktop.Items, "靠右并收纳", "Tuck right", () => TuckDesktopNow(true));
        ActionItem(desktop.Items, "移回中央，停止自动隐藏", "Center and stop automatic hiding", CenterDesktop);
        desktop.Items.Add(new Separator());
        var auto = ActionItem(desktop.Items, "贴边后自动收纳", "Automatically tuck at an edge", () => { preferences.EdgeTuck = !preferences.EdgeTuck; if (preferences.EdgeTuck) preferences.EdgeSnap = true; else RevealTucked(); UpdateDesktopTimer(); SavePreferences(); });
        auto.IsCheckable = true; auto.IsChecked = preferences.EdgeTuck;
        ActionItem(desktop.Items, "桌面与收纳设置…", "Desktop & tuck settings…", OpenWorkspace);
        var usage = Group("洞察与记录", "Insights & history");
        ActionItem(usage.Items, "本月 AI 战报…", "Monthly AI Digest…", () => OpenInsights(5));
        ActionItem(usage.Items, "模型分布…", "Model spend…", () => OpenInsights(4));
        ActionItem(usage.Items, "用量预估…", "Usage forecast…", () => OpenInsights());
        ActionItem(usage.Items, "月记录 / 热力图…", "Months / Heatmap…", () => OpenMonthlyActivity(this, new RoutedEventArgs()));
        ActionItem(usage.Items, "历史趋势…", "Usage history…", () => OpenHistory(this, new RoutedEventArgs()));
        ActionItem(usage.Items, "计量记录…", "Measurements…", () => OpenTasks(this, new RoutedEventArgs()));
        var source = Group("连接与刷新", "Connection & refresh");
        ActionItem(source.Items, "立即刷新", "Refresh now", () => RefreshNow(this, new RoutedEventArgs()));
        var pause = ActionItem(source.Items, "暂停自动刷新", "Pause automatic refresh", ToggleSampling); pause.IsCheckable = true; pause.IsChecked = paused;
        ActionItem(source.Items, "Windows 账户登录 / 数据源", "Windows sign-in / Data source", () => OpenSource(this, new RoutedEventArgs()));
        ActionItem(source.Items, "在系统浏览器打开页面", "Open in system browser", OpenSystemBrowser);
        ActionItem(source.Items, "连接诊断…", "Connection diagnostics…", () => OpenInsights(2));
        menu.Items.Add(new Separator());
        ActionItem(menu.Items, "检查更新…", "Check for updates…", OpenUpdates);
        ActionItem(menu.Items, "关于…", "About…", OpenAbout);
        ActionItem(menu.Items, "退出 Copilot Pulse", "Exit Copilot Pulse", Close);
        UiText.Apply(menu);
        return menu;
    }

    private void ShowSettings(object sender, RoutedEventArgs e)
    {
        var menu = BuildSettingsMenu();
        menu.PlacementTarget = (Button)sender;
        menu.IsOpen = true;
    }

    private static void OpenSystemBrowser()
    {
        if (!App.Demo) Process.Start(new ProcessStartInfo(SourceMonitor.Target) { UseShellExecute = true });
    }

    private void CreateTray()
    {
        trayIcon = BrandIcon.CreateTray();
        tray = new Forms.NotifyIcon { Text = "Copilot Pulse · 本月用量", Visible = true, Icon = trayIcon };
        tray.DoubleClick += (_, _) => Dispatcher.Invoke(() => { Show(); Activate(); });
        var menu = BuildTrayMenu();
        tray.ContextMenuStrip = menu;
        UpdateTrayTooltip();
    }

    internal string TrayUsageText()
    {
        string amount = data == null ? UiText.T("尚未同步", "Not synced") : Money(data.Total);
        string freshness = SamplingHealthText().Label;
        string updated = data?.FetchedAt.ToLocalTime().ToString("MM/dd HH:mm") ?? "—";
        string text = UiText.T($"Copilot Pulse · 本月 {amount}\n{freshness}\n最近成功 {updated}", $"Copilot Pulse · This month {amount}\n{freshness}\nLast success {updated}");
        // NotifyIcon supports at most 127 UTF-16 code units, including line breaks.
        int length = Math.Min(127, text.Length);
        if (length > 0 && char.IsHighSurrogate(text[length - 1])) length--;
        return text[..length];
    }
    private void UpdateTrayTooltip()
    {
        if (tray == null) return;
        string text = TrayUsageText();
        if (!string.Equals(tray.Text, text, StringComparison.Ordinal)) tray.Text = text;
    }

    private Forms.ContextMenuStrip BuildTrayMenu()
    {
        var menu = new Forms.ContextMenuStrip { Renderer = new DarkTrayRenderer(), BackColor = DarkTrayRenderer.Surface, ForeColor = DarkTrayRenderer.Text, Font = new System.Drawing.Font("Segoe UI", 9.5f), Padding = new Forms.Padding(4, 5, 4, 5), ShowImageMargin = false };
        menu.Items.Add(UiText.T("恢复桌面操作（取消穿透/锁定）", "Restore desktop interaction"), null, (_, _) => Dispatcher.Invoke(RestoreDesktopInteraction));
        menu.Items.Add(UiText.T("任务与桌面 / 月度归档…", "Tasks & desktop / Monthly archives…"), null, (_, _) => Dispatcher.Invoke(OpenWorkspace));
        menu.Items.Add(UiText.T("隐藏 / 显示金额", "Hide / Show amounts"), null, (_, _) => Dispatcher.Invoke(ToggleAmountPrivacy));
        menu.Items.Add(UiText.T("添加阶段标记…", "Add stage marker…"), null, (_, _) => Dispatcher.Invoke(AddTaskMarker));
        menu.Items.Add(UiText.T("立即结束任务", "Finish task now"), null, (_, _) => Dispatcher.Invoke(FinishTaskImmediately));
        menu.Items.Add(UiText.Translate("设置…"), null, (_, _) => Dispatcher.Invoke(OpenPreferences));
        menu.Items.Add(UiText.T("关于…", "About…"), null, (_, _) => Dispatcher.Invoke(OpenAbout));
        menu.Items.Add(UiText.T("开始 / 结束任务", "Start / End task"), null, (_, _) => Dispatcher.Invoke(() => { Show(); Activate(); ToggleRecordPoint(this, new RoutedEventArgs()); }));
        menu.Items.Add(UiText.T("最近任务…", "Recent tasks…"), null, (_, _) => Dispatcher.Invoke(() => OpenTasks(this, new RoutedEventArgs())));
        menu.Items.Add(UiText.T(paused ? "恢复采样" : "暂停采样", paused ? "Resume sampling" : "Pause sampling"), null, (_, _) => Dispatcher.Invoke(ToggleSampling));
        menu.Items.Add(UiText.T("用量预估…", "Usage forecast…"), null, (_, _) => Dispatcher.Invoke(() => OpenInsights()));
        menu.Items.Add(UiText.T("模型分布…", "Model spend…"), null, (_, _) => Dispatcher.Invoke(() => OpenInsights(4)));
        menu.Items.Add(UiText.T("本月 AI 战报…", "Monthly AI Digest…"), null, (_, _) => Dispatcher.Invoke(() => OpenInsights(5)));
        menu.Items.Add("显示小组件", null, (_, _) => Dispatcher.Invoke(() => { Show(); Activate(); }));
        menu.Items.Add(UiText.T("灵动岛模式", "Dynamic Island mode"), null, (_, _) => Dispatcher.Invoke(() => SetDisplayMode("island")));
        menu.Items.Add("迷你数字模式", null, (_,_) => Dispatcher.Invoke(() => SetDisplayMode("mini")));
        menu.Items.Add("展开完整模式", null, (_,_) => Dispatcher.Invoke(() => SetDisplayMode("full")));
        menu.Items.Add("立即刷新", null, (_, _) => Dispatcher.Invoke(() => RefreshNow(this, new RoutedEventArgs())));
        menu.Items.Add("换肤与背景…", null, (_, _) => Dispatcher.Invoke(() => OpenSkins(this, new RoutedEventArgs())));
        menu.Items.Add("用量历史", null, (_, _) => Dispatcher.Invoke(() => OpenHistory(this, new RoutedEventArgs())));
        menu.Items.Add("Windows 账户登录 / 数据源", null, (_, _) => Dispatcher.Invoke(() => OpenSource(this, new RoutedEventArgs())));
        menu.Items.Add("在系统浏览器打开页面", null, (_, _) => Dispatcher.Invoke(OpenSystemBrowser));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出", null, (_, _) => Dispatcher.Invoke(Close));
        foreach (Forms.ToolStripItem item in menu.Items) if (item is not Forms.ToolStripSeparator) { item.Padding = new Forms.Padding(12, 7, 12, 7); item.Text = UiText.Translate(item.Text ?? ""); }
        return menu;
    }

    private void Capture(string path)
    {
        UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(ActualWidth * 2), (int)Math.Ceiling(ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(this);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var output = File.Create(path); encoder.Save(output);
    }
}
