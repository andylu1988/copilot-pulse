using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace CopilotPulse;

public partial class MainWindow
{
    private SettingsWindow? settingsWindow;
    private readonly UsageWarnings usageWarnings = new();
    private string currentZone = "";
    private DateTimeOffset nextZoneCheck;
    private string? lastTrayLang;
    private bool? lastTrayHide;
    private bool? lastHotkeysEnabled;
    private void OpenPreferences()
    {
        if (settingsWindow != null) { settingsWindow.Show(); settingsWindow.Activate(); return; }
        settingsWindow = new SettingsWindow(preferences, ApplySettings, SkinEdited, BuildDesktopOptions) { Owner = this };
        settingsWindow.Closed += (_, _) => { settingsWindow = null; DisplayArt.TrimCaches(); };
        settingsWindow.Show();
    }
    private void ApplySettings()
    {
        SettingsPolicy.Normalize(preferences);
        SynchronizeTaskBaseline();
        UiText.Language = preferences.Language;
        if (diagnosticEntry != null) diagnosticEntry.Content = UiText.T("连接诊断", "Connection diagnostics");
        nextRefresh = DateTimeOffset.Now.AddSeconds(preferences.RefreshSeconds);
        SkinEdited();
        skinWindow?.RefreshSelection();
        if (data != null) { lastAccountCardsSignature = null; RenderData(data); }
        SetStatus(status);
        UiText.Apply(this);
        if (tasksWindow != null) { tasksWindow.ApplyLanguage(); _ = tasksWindow.ReloadAsync(); }
        RefreshUpdateBadge();
        if (historyWindow != null) { UiText.Apply(historyWindow); _ = historyWindow.ReloadAsync(); }
        if (recordingWindow != null)
        {
            if (string.IsNullOrWhiteSpace(preferences.MeasurementBaselineUtc)) recordingWindow.Close();
            else { UiText.Apply(recordingWindow); _ = recordingWindow.ReloadAsync(); }
        }
        if (tray != null)
        {
            if (lastTrayLang != preferences.Language || lastTrayHide != preferences.HideAmounts)
            {
                lastTrayLang = preferences.Language;
                lastTrayHide = preferences.HideAmounts;
                var old = tray.ContextMenuStrip;
                tray.ContextMenuStrip = BuildTrayMenu();
                old?.Dispose();
            }
            UpdateTrayTooltip();
        }
        _ = RefreshMiniHistoryAsync();
        EvaluateWarning(false);
        if (lastHotkeysEnabled != preferences.GlobalHotkeys) { lastHotkeysEnabled = preferences.GlobalHotkeys; ConfigureHotkeys(); }
        EvaluateReminders(true); UpdateDesktopTimer();
        insightsWindow?.Close(); diagnosticsWindow?.Close();
        if (monitor != null) monitor.ColdSleepEnabled = preferences.WebViewColdSleep;
        ExportStatusSummaryIfEnabled();
        ApplyScheduledSkinIfNeeded();
        RefreshIslandView();
        RefreshPacingBar();
        RefreshIslandGlowRing();
        SavePreferences();
    }
    private void EvaluateWarning(bool notify)
    {
        RefreshUsageProgress();
        if (data == null) return;
        var active = usageWarnings.Active(data, preferences);
        WarningBox.Visibility = active.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        string message = preferences.WarningMode == "amount"
            ? UiText.T($"本月用量已达 {Money(data.Total)}，警告阈值 {Money(preferences.WarningAmount)}。", $"Monthly usage {Money(data.Total)} reached your {Money(preferences.WarningAmount)} warning threshold.")
            : UiText.T($"{active.Count} 个账户已达到 {preferences.WarningPercent:0.##}% 配额警告阈值。", $"{active.Count} account(s) reached the {preferences.WarningPercent:0.##}% quota warning threshold.");
        WarningTitle.Text = UiText.T("用量警告 · 已达到阈值", "Usage warning · Threshold reached");
        WarningText.Text = message;
        if (notify) EvaluateReminders(true);
    }
    private void CheckSystemZone()
    {
        if (DateTimeOffset.UtcNow < nextZoneCheck) return;
        nextZoneCheck = DateTimeOffset.UtcNow.AddMinutes(1);
        settingsWindow?.UpdateClock();
        // Clear .NET's cached Windows timezone so changes in Windows Settings take effect while running.
        TimeZoneInfo.ClearCachedData();
        string zone = TimeZoneInfo.Local.Id + TimeZoneInfo.Local.GetUtcOffset(DateTimeOffset.Now);
        if (zone == currentZone) return;
        currentZone = zone;
        _ = RefreshMiniHistoryAsync();
        if (historyWindow != null) _ = historyWindow.ReloadAsync();
        if (recordingWindow != null) _ = recordingWindow.ReloadAsync();
        settingsWindow?.UpdateClock();
    }
}

internal sealed partial class SettingsWindow : Window
{
    private readonly Preferences preferences;
    private readonly Action changed;
    private readonly Func<Window, string, UIElement>? desktopOptions;
    private bool building;
    private readonly Action appearanceChanged;
    internal SkinPicker? SkinEditor { get; private set; }
    private Grid? skinEditorHost;
    private StackPanel body = new();
    private TextBlock? zoneText, resetText;
    private TextBox? threshold;
    private TextBlock? error;
    internal SettingsWindow(Preferences preferences, Action changed, Action? appearanceChanged = null, Func<Window, string, UIElement>? desktopOptions = null)
    {
        this.desktopOptions = desktopOptions; this.preferences = preferences; this.changed = changed; this.appearanceChanged = appearanceChanged ?? changed;
        Title = UiText.T("Copilot Pulse · 设置", "Copilot Pulse · Settings"); Icon = BrandIcon.Window;
        InitializeShell();
        Build();
    }
    private TextBlock Label(string text, double size = 12)
    {
        var label = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 7) };
        body.Children.Add(label); return label;
    }
    private void Section(string zh, string en) { var label = Label(UiText.T(zh, en), 13); label.Margin = new Thickness(0, 18, 0, 9); label.FontWeight = FontWeights.SemiBold; }
    private ComboBox Choices(string[] labels, int selected, Action<int> update)
    {
        var box = new ComboBox { ItemsSource = labels, SelectedIndex = selected, MinHeight = 32, Margin = new Thickness(0, 0, 0, 6) };
        // Explicit colors also keep native popup/selection readable under light and dark Windows themes.
        box.Background = Brushes.White; box.Foreground = Brushes.Black;
        box.SelectionChanged += (_, _) => { if (!building && box.SelectedIndex >= 0) update(box.SelectedIndex); };
        body.Children.Add(box); return box;
    }
    private void Build()
    {
        building = true; SkinEditor = null; skinEditorHost = null; BeginPages();
        Page("general", "常规", "General", "语言和采样频率", "Language and sampling interval");
        BuildStartupOption();
        Section("语言 / Language", "Language / 语言");
        Choices(new[] { "简体中文", "English" }, preferences.Language == "en" ? 1 : 0, i => { preferences.Language = i == 1 ? "en" : "zh-CN"; changed(); Build(); });
        Section("数据刷新频率", "Data refresh interval");
        Choices(Array.ConvertAll(SettingsPolicy.RefreshOptions, n => UiText.T($"{n} 秒", $"{n} seconds")), Array.IndexOf(SettingsPolicy.RefreshOptions, preferences.RefreshSeconds), i => { preferences.RefreshSeconds = SettingsPolicy.RefreshOptions[i]; changed(); });
        Section("内存与状态集成", "Memory & local status export");
        Check("后台空闲后释放 WebView2 进程（极致省内存）", "Release background WebView2 process when idle (ultra-low memory)", preferences.WebViewColdSleep, v => preferences.WebViewColdSleep = v);
        Label(UiText.T("开启后在后台采集完成约 15 秒后释放浏览器实例，保留登录会话，下次刷新时重新启动；适合刷新间隔较长或低内存设备。", "Releases the browser instance ~15s after background refresh while keeping your sign-in profile; best for longer intervals or low-memory devices."), 10);
        Check("导出只读脱敏状态摘要 (status-summary.json)", "Export sanitized local summary (status-summary.json)", preferences.ExportStatusSummary, v => preferences.ExportStatusSummary = v);
        Label(UiText.T("写入数据目录供终端提示符 / 外部工具读取，仅含汇总数值、速率与状态，不含账户名或登录凭据。", "Writes summary metrics to the data folder for terminal prompts or tools; excludes account names and credentials."), 10);
        TextBlock? snippetStatus = null;
        var snippetBar = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
        void AddSnippetBtn(string labelZh, string labelEn, string kind)
        {
            var btn = new Button { Content = UiText.T(labelZh, labelEn), Padding = new Thickness(9, 5, 9, 5), Margin = new Thickness(0, 0, 6, 4) };
            btn.Click += (_, _) =>
            {
                string summaryPath = System.IO.Path.Combine(App.DataDirectory, "status-summary.json");
                try
                {
                    Clipboard.SetText(IntegrationService.TerminalSnippet(kind, summaryPath));
                    if (snippetStatus != null)
                    {
                        snippetStatus.Foreground = Brushes.LightGreen;
                        snippetStatus.Text = UiText.T($"已复制 {labelZh} 配置片段。", $"Copied {labelEn} snippet.");
                    }
                }
                catch (System.Runtime.InteropServices.COMException) { }
            };
            snippetBar.Children.Add(btn);
        }
        AddSnippetBtn("复制 PowerShell", "Copy PowerShell", "powershell");
        AddSnippetBtn("复制 Oh My Posh", "Copy Oh My Posh", "ohmyposh");
        AddSnippetBtn("复制 Starship", "Copy Starship", "starship");
        body.Children.Add(snippetBar);
        snippetStatus = Label("", 10);
        Page("skins", "皮肤", "Skins", "选择皮肤、实时预览与特效调节", "Skin gallery, live preview and effects");
        skinEditorHost = new Grid(); body.Children.Add(skinEditorHost);
        Page("appearance", "外观", "Appearance", "皮肤动画与数字字体", "Skin animation and number font");
        Section("皮肤动画帧率", "Skin animation frame rate");
        Choices(Array.ConvertAll(SettingsPolicy.FpsOptions, n => $"{n} FPS"), Array.IndexOf(SettingsPolicy.FpsOptions, preferences.AnimationFps), i => { preferences.AnimationFps = SettingsPolicy.FpsOptions[i]; changed(); });
        var motion = new CheckBox { Content = UiText.T("减少动态效果", "Reduce motion"), IsChecked = preferences.ReduceMotion, Margin = new Thickness(0, 4, 0, 0) };
        motion.SetResourceReference(Control.ForegroundProperty, "SkinText");
        motion.Click += (_, _) => { preferences.ReduceMotion = motion.IsChecked == true; changed(); }; body.Children.Add(motion);
        Section("架构与能效优化", "Architecture & power efficiency");
        Label(PlatformRuntime.OptimizationSummary(), 11);
        Section("数字字体", "Number font");
        Choices(Array.ConvertAll(SettingsPolicy.NumberFonts, f => f == "skin" ? UiText.T("跟随皮肤（液晶 / 像素 / 辉光管）", "Follow skin (LCD / pixels / nixie)") : f), Array.IndexOf(SettingsPolicy.NumberFonts, preferences.NumberFont), i => { preferences.NumberFont = SettingsPolicy.NumberFonts[i]; changed(); Build(); });
        var fontPreview = Label("$1,234.56  ·  78.90%", 26);
        fontPreview.FontFamily = new FontFamily(SettingsPolicy.ResolveFont("Segoe UI", preferences));
        Section("昼夜自动换肤", "Day / night auto-skin");
        var autoSkin = new CheckBox { Content = UiText.T("按昼夜时段自动切换皮肤（日间护眼 / 夜间酷炫）", "Automatically switch skins by time of day"), IsChecked = preferences.AutoSkinByTime, Margin = new Thickness(0, 2, 0, 8) };
        autoSkin.SetResourceReference(Control.ForegroundProperty, "SkinText");
        autoSkin.Click += (_, _) => { preferences.AutoSkinByTime = autoSkin.IsChecked == true; changed(); };
        body.Children.Add(autoSkin);
        var skinChoices = Array.FindAll(SkinTheme.Catalog, s => s.Id != "custom");
        var skinScheduleGrid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        skinScheduleGrid.ColumnDefinitions.Add(new ColumnDefinition());
        skinScheduleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        skinScheduleGrid.ColumnDefinitions.Add(new ColumnDefinition());
        var daySkinBox = new ComboBox { ItemsSource = skinChoices, DisplayMemberPath = "Name", SelectedValuePath = "Id", SelectedValue = preferences.DaySkinId, Padding = new Thickness(6, 4, 6, 4), Background = Brushes.White, Foreground = Brushes.Black };
        daySkinBox.SelectionChanged += (_, _) => { if (!building && daySkinBox.SelectedValue is string id) { preferences.DaySkinId = id; changed(); } };
        var nightSkinBox = new ComboBox { ItemsSource = skinChoices, DisplayMemberPath = "Name", SelectedValuePath = "Id", SelectedValue = preferences.NightSkinId, Padding = new Thickness(6, 4, 6, 4), Background = Brushes.White, Foreground = Brushes.Black };
        nightSkinBox.SelectionChanged += (_, _) => { if (!building && nightSkinBox.SelectedValue is string id) { preferences.NightSkinId = id; changed(); } };
        var dayLabel = new TextBlock { Text = UiText.T($"日间 ({preferences.DayStartHour:00}:00 起)", $"Day (from {preferences.DayStartHour:00}:00)"), FontSize = 10, Margin = new Thickness(0, 0, 0, 3) };
        dayLabel.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
        var nightLabel = new TextBlock { Text = UiText.T($"夜间 ({preferences.NightStartHour:00}:00 起)", $"Night (from {preferences.NightStartHour:00}:00)"), FontSize = 10, Margin = new Thickness(0, 0, 0, 3) };
        nightLabel.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
        var dayStack = new StackPanel(); dayStack.Children.Add(dayLabel); dayStack.Children.Add(daySkinBox);
        var nightStack = new StackPanel(); nightStack.Children.Add(nightLabel); nightStack.Children.Add(nightSkinBox);
        Grid.SetColumn(nightStack, 2);
        skinScheduleGrid.Children.Add(dayStack); skinScheduleGrid.Children.Add(nightStack);
        body.Children.Add(skinScheduleGrid);
        if (desktopOptions != null) body.Children.Add(desktopOptions(this, "appearance"));
        BuildMiniIslandPage();
        Page("warnings", "预算与阈值", "Budget & limits", "月度参考预算与超限警告", "Monthly budget target and threshold alerts");
        Section("月度参考预算 / 阈值", "Monthly budget / threshold");
        Choices(new[] { UiText.T("各账户配额百分比 (%)", "Per-account quota percentage (%)"), UiText.T("本月合计金额 (USD)", "Monthly total amount (USD)") }, preferences.WarningMode == "amount" ? 1 : 0, i => { preferences.WarningMode = i == 1 ? "amount" : "percent"; changed(); Build(); });
        Label(UiText.T("当前阈值（USD / %）", "Target threshold (USD / %)"));
        var input = new Grid(); input.ColumnDefinitions.Add(new ColumnDefinition()); input.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        threshold = new TextBox { Text = (preferences.WarningMode == "amount" ? preferences.WarningAmount : preferences.WarningPercent).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), Padding = new Thickness(8), Background = Brushes.White, Foreground = Brushes.Black };
        input.Children.Add(threshold);
        var apply = new Button { Content = UiText.T("应用", "Apply"), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(apply, 1); input.Children.Add(apply); body.Children.Add(input); apply.Click += (_, _) => CommitThreshold();
        threshold.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) { CommitThreshold(); e.Handled = true; } };
        error = Label("", 11); error.Foreground = Brushes.OrangeRed;
        Label(UiText.T("金额阈值用于主面板节奏条、任务栏进度条与灵动岛光圈进度；未修改时默认按 $1,000 参考。百分比范围 1–100，金额范围 $0.01–$1,000,000,000。", "Amount threshold drives the pacing bar, taskbar progress, and Island glow ring (defaults to $1,000). Percent: 1–100; amount: $0.01–$1,000,000,000."), 10);
        Section("超限警告开关", "Threshold warning alerts");
        var warning = new CheckBox { Content = UiText.T("达到阈值时弹出警告（主面板横幅 + 系统通知）", "Alert when threshold is reached (widget banner + notification)"), IsChecked = preferences.WarningEnabled, Margin = new Thickness(0, 0, 0, 7) };
        warning.SetResourceReference(Control.ForegroundProperty, "SkinText");
        warning.Click += (_, _) => { preferences.WarningEnabled = warning.IsChecked == true; changed(); }; body.Children.Add(warning);
        Label(UiText.T("关闭后不再弹出警告横幅或系统通知，但已设定的金额阈值仍会继续用于进度条与灵动岛光圈。提醒冷却与免打扰请在「通知与提醒」页设置。", "When off, warning banners and notifications are muted while your amount threshold still drives progress bars and the Island ring. Configure cooldowns and quiet hours in Notifications."), 10);
        BuildReminderSettings();
        Page("measurement", "任务计量与时间", "Tasks & time", "任务结算、本机时区与自定义基准", "Task settlement, local timezone and baseline");
        if (desktopOptions != null) body.Children.Add(desktopOptions(this, "measurement"));
        Section("系统时间与配额重置", "System time and quota reset"); zoneText = Label("", 11); resetText = Label("", 11); UpdateClock();
        Section("基准周期增量", "Baseline Period Delta");
        string baselineDate = DateTime.Today.ToString("yyyy-MM-dd"), baselineTime = "00:00";
        if (DateTimeOffset.TryParse(preferences.MeasurementBaselineUtc, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind | System.Globalization.DateTimeStyles.AllowWhiteSpaces, out var savedBaseline)) { var localSaved = SystemClock.Local(savedBaseline); baselineDate = localSaved.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); baselineTime = localSaved.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture); }
        var baselineGrid = new Grid(); baselineGrid.ColumnDefinitions.Add(new ColumnDefinition()); baselineGrid.ColumnDefinitions.Add(new ColumnDefinition());
        var dateBox = new TextBox { Text = baselineDate, Padding = new Thickness(8), Margin = new Thickness(0, 0, 6, 6), Background = Brushes.White, Foreground = Brushes.Black };
        var timeBox = new TextBox { Text = baselineTime, Padding = new Thickness(8), Margin = new Thickness(6, 0, 0, 6), Background = Brushes.White, Foreground = Brushes.Black };
        Grid.SetColumn(dateBox, 0); Grid.SetColumn(timeBox, 1); baselineGrid.Children.Add(dateBox); baselineGrid.Children.Add(timeBox); body.Children.Add(baselineGrid);
        var baselineActions = new WrapPanel();
        var baselineSave = new Button { Content = UiText.T("保存基准时间", "Save baseline"), Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 6, 0) };
        var baselineClear = new Button { Content = UiText.T("清除", "Clear"), Padding = new Thickness(10, 7, 10, 7) };
        var baselineError = Label("", 11); baselineError.Foreground = Brushes.OrangeRed;
        baselineSave.Click += (_, _) => { baselineError.Foreground = Brushes.OrangeRed; if (!SystemClock.TryParseLocalMinute(dateBox.Text, timeBox.Text, out var utc) || utc > DateTimeOffset.UtcNow) { baselineError.Text = UiText.T("请输入不晚于当前的有效本机日期和时间。", "Enter a valid local date/time no later than now."); return; } preferences.MeasurementBaselineUtc = utc.ToString("O", System.Globalization.CultureInfo.InvariantCulture); baselineError.Foreground = Brushes.LimeGreen; baselineError.Text = UiText.T("已保存基准：" + SystemClock.Local(utc).ToString("yyyy/MM/dd HH:mm") + "（本机时间）", "Baseline saved: " + SystemClock.Local(utc).ToString("yyyy/MM/dd HH:mm") + " (local time)"); changed(); };
        baselineClear.Click += (_, _) => { preferences.MeasurementBaselineUtc = ""; dateBox.Text = DateTime.Today.ToString("yyyy-MM-dd"); timeBox.Text = "00:00"; baselineError.Foreground = Brushes.OrangeRed; baselineError.Text = UiText.T("基准时间已清除。", "Baseline cleared."); changed(); };
        baselineActions.Children.Add(baselineSave); baselineActions.Children.Add(baselineClear); body.Children.Add(baselineActions);
        Label(UiText.T("格式：YYYY-MM-DD 和 HH:mm。输入的是本机时间；保存后转换为绝对 UTC，时区变化不会改写基准点。自定义区间会持续保存采样记录。", "Format: YYYY-MM-DD and HH:mm. Input is local time and is saved as absolute UTC; timezone changes do not move the baseline. Samples continue to be recorded for the custom period."), 10);
        if (desktopOptions != null) { Page("desktop", "桌面与收纳", "Desktop & tuck", "贴边、收纳与窗口位置", "Screen edges, tuck and window position"); body.Children.Add(desktopOptions(this, "desktop")); }
        Page("updates", "更新与链接", "Updates & links", "版本更新与使用文档", "Version updates and documentation");
        Section("在线更新", "Online updates");
        var updates = new Button { Content = UiText.T("检查新版本 / 下载更新…", "Check version / download update…"), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 10), HorizontalAlignment = HorizontalAlignment.Left };
        updates.Click += (_, _) => { if (Owner is MainWindow main) main.OpenUpdates(); }; body.Children.Add(updates);
        Label(UiText.T("默认使用个人公开仓库，无需登录 GitHub。也可选择 EMU 私有仓库。更新保留历史、登录和设置。", "Updates use the public personal repository without GitHub sign-in. The private EMU mirror is optional. Updates retain history, sign-in and preferences."), 10);
        Section("网页链接", "Web links");
        var links = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        void Link(string label, string url) { var button = new Button { Content = label + " ↗", Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(12, 7, 12, 7) }; button.Click += (_, _) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); links.Children.Add(button); }

        Link(UiText.T("用量网页", "Usage page"), SourceMonitor.Target);
        Link(UiText.T("使用文档", "User guide"), "https://github.com/andylu1988/copilot-pulse#readme");
        Link(UiText.T("EMU 项目", "EMU project"), "https://github.com/andylu_microsoft/copilot-pulse"); body.Children.Add(links);
        EndPages(); building = false;
    }
    private void BuildMiniIslandPage()
    {
        Page("mini_island", "迷你与灵动岛", "Mini & Island", "实时预览并定制迷你卡片与灵动岛显示内容", "Live preview and customize Mini tile & Dynamic Island");

        // --- Section 1: Dynamic Island ---
        Section("桌面灵动岛预览与内容", "Dynamic Island preview & slots");
        var islandStage = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(14, 14, 14, 14), Margin = new Thickness(0, 0, 0, 10) };
        islandStage.SetResourceReference(Border.BackgroundProperty, "SkinChart");
        islandStage.SetResourceReference(Border.BorderBrushProperty, "SkinEdge");
        var previewGlow = new Border { HorizontalAlignment = HorizontalAlignment.Center, CornerRadius = new CornerRadius(18), Padding = new Thickness(2), BorderThickness = new Thickness(2) };
        var previewPill = new Border { Height = 32, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), Padding = new Thickness(14, 0, 14, 0) };
        previewPill.SetResourceReference(Border.BackgroundProperty, "SkinPanel");
        previewPill.SetResourceReference(Border.BorderBrushProperty, "SkinEdge");
        var pillStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var dot = new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, Margin = new Thickness(0, 0, 8, 0) };
        dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "SkinAccent");
        var pvPrimary = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        pvPrimary.SetResourceReference(TextBlock.ForegroundProperty, "SkinText");
        var pvSep2 = new TextBlock { Text = " · ", FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        pvSep2.SetResourceReference(TextBlock.ForegroundProperty, "SkinFaint");
        var pvSlot2 = new TextBlock { FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center };
        pvSlot2.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
        var pvSep3 = new TextBlock { Text = " · ", FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
        pvSep3.SetResourceReference(TextBlock.ForegroundProperty, "SkinFaint");
        var pvSlot3 = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        pvSlot3.SetResourceReference(TextBlock.ForegroundProperty, "SkinAccent");
        pillStack.Children.Add(dot); pillStack.Children.Add(pvPrimary); pillStack.Children.Add(pvSep2); pillStack.Children.Add(pvSlot2); pillStack.Children.Add(pvSep3); pillStack.Children.Add(pvSlot3);
        previewPill.Child = pillStack;
        previewGlow.Child = previewPill;
        islandStage.Child = previewGlow;
        body.Children.Add(islandStage);

        string SampleIslandText(string key)
        {
            bool hide = preferences.HideAmounts;
            return key switch
            {
                "total" => hide ? "••••" : "$253.18",
                "today" => hide ? UiText.T("今 ••••", "Today ••••") : UiText.T("今 +$4.20", "Today +$4.20"),
                "7d" => hide ? UiText.T("7天 ••••", "7d ••••") : UiText.T("7天 +$38.50", "7d +$38.50"),
                "task" => hide ? UiText.T("任务 ••••", "Task ••••") : UiText.T("任务 +$1.80", "Task +$1.80"),
                "model" => "Gemini 69%",
                "budget" => UiText.T("预算 25%", "Budget 25%"),
                "rate" => hide ? "••••/h" : "$2.40/h",
                "auto" => hide ? UiText.T("今 ••••", "Today ••••") : "$2.40/h",
                _ => ""
            };
        }

        void RefreshPreviews()
        {
            previewGlow.BorderBrush = preferences.IslandGlowRing ? SkinTheme.Resolve(SkinTheme.Current.Accent) : Brushes.Transparent;
            pvPrimary.Text = SampleIslandText(preferences.IslandPrimaryMetric);
            string s2 = SampleIslandText(preferences.IslandSlot2);
            pvSlot2.Text = s2;
            pvSlot2.Visibility = pvSep2.Visibility = string.IsNullOrEmpty(s2) ? Visibility.Collapsed : Visibility.Visible;
            string s3Key = preferences.IslandSlot3 == "auto" ? "rate" : preferences.IslandSlot3;
            string s3 = s3Key == preferences.IslandSlot2 ? "" : SampleIslandText(preferences.IslandSlot3);
            pvSlot3.Text = s3;
            pvSlot3.Visibility = pvSep3.Visibility = string.IsNullOrEmpty(s3) ? Visibility.Collapsed : Visibility.Visible;
        }

        string[] pKeys = { "total", "today", "7d", "task" };
        string[] s2Keys = { "model", "today", "7d", "budget", "rate", "task", "none" };
        string[] s3Keys = { "auto", "rate", "today", "budget", "model", "task", "none" };

        ComboBox? pBox = null, s2Box = null, s3Box = null;
        var presets = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        void PresetBtn(string zh, string en, string p, string s2, string s3)
        {
            var b = new Button { Content = UiText.T(zh, en), Padding = new Thickness(9, 5, 9, 5), Margin = new Thickness(0, 0, 6, 6), FontSize = 11 };
            b.Click += (_, _) =>
            {
                preferences.IslandPrimaryMetric = p; preferences.IslandSlot2 = s2; preferences.IslandSlot3 = s3;
                building = true;
                if (pBox != null) pBox.SelectedIndex = Math.Max(0, Array.IndexOf(pKeys, p));
                if (s2Box != null) s2Box.SelectedIndex = Math.Max(0, Array.IndexOf(s2Keys, s2));
                if (s3Box != null) s3Box.SelectedIndex = Math.Max(0, Array.IndexOf(s3Keys, s3));
                building = false;
                RefreshPreviews();
                changed();
            };
            presets.Children.Add(b);
        }
        PresetBtn("极简 (1项)", "Minimal (1)", "total", "none", "none");
        PresetBtn("窄版 · 今日 (2项)", "Compact · Today (2)", "total", "today", "none");
        PresetBtn("窄版 · 模型 (2项)", "Compact · Model (2)", "total", "model", "none");
        PresetBtn("默认 (3项)", "Default (3)", "total", "today", "model");
        PresetBtn("专注 (3项)", "Focus (3)", "total", "task", "rate");
        body.Children.Add(presets);

        string IslandSlotName(string k) => k switch
        {
            "total" => UiText.T("本月累计", "Monthly total"),
            "today" => UiText.T("今日增量", "Today delta"),
            "7d" => UiText.T("7天增量", "7d delta"),
            "task" => UiText.T("任务增量", "Task delta"),
            "model" => UiText.T("主力模型", "Top model"),
            "budget" => UiText.T("预算进度 %", "Budget %"),
            "rate" => UiText.T("消耗速率 $/h", "Burn rate $/h"),
            "auto" => UiText.T("自动（速率/今日）", "Auto (rate/today)"),
            _ => UiText.T("关闭", "Off")
        };

        Label(UiText.T("主数字（第一项）", "Primary (slot 1)"), 11);
        pBox = Choices(Array.ConvertAll(pKeys, IslandSlotName), Math.Max(0, Array.IndexOf(pKeys, preferences.IslandPrimaryMetric)), i => { preferences.IslandPrimaryMetric = pKeys[i]; RefreshPreviews(); changed(); });
        Label(UiText.T("第二项", "Slot 2"), 11);
        s2Box = Choices(Array.ConvertAll(s2Keys, IslandSlotName), Math.Max(0, Array.IndexOf(s2Keys, preferences.IslandSlot2)), i => { preferences.IslandSlot2 = s2Keys[i]; RefreshPreviews(); changed(); });
        Label(UiText.T("第三项", "Slot 3"), 11);
        s3Box = Choices(Array.ConvertAll(s3Keys, IslandSlotName), Math.Max(0, Array.IndexOf(s3Keys, preferences.IslandSlot3)), i => { preferences.IslandSlot3 = s3Keys[i]; RefreshPreviews(); changed(); });

        var glowBox = new CheckBox { Content = UiText.T("灵动岛光圈（12 点顺时针同步阈值进度）", "Island glow ring (clockwise budget progress)"), IsChecked = preferences.IslandGlowRing, Margin = new Thickness(0, 2, 0, 6) };
        glowBox.SetResourceReference(Control.ForegroundProperty, "SkinText");
        glowBox.Click += (_, _) => { preferences.IslandGlowRing = glowBox.IsChecked == true; RefreshPreviews(); changed(); };
        body.Children.Add(glowBox);

        var clickBox = new CheckBox { Content = UiText.T("单击胶囊展开 / 收起抽屉（按住拖动移动位置）", "Click pill to toggle drawer (drag to move)"), IsChecked = preferences.IslandClickToExpand, Margin = new Thickness(0, 0, 0, 6) };
        clickBox.SetResourceReference(Control.ForegroundProperty, "SkinText");
        clickBox.Click += (_, _) => { preferences.IslandClickToExpand = clickBox.IsChecked == true; changed(); };
        body.Children.Add(clickBox);

        var hoverBox = new CheckBox { Content = UiText.T("悬停自动展开三段式抽屉", "Auto-expand 3-tier drawer on hover"), IsChecked = preferences.IslandAutoExpandOnHover, Margin = new Thickness(0, 0, 0, 6) };
        hoverBox.SetResourceReference(Control.ForegroundProperty, "SkinText");
        body.Children.Add(hoverBox);

        Label(UiText.T("悬停展开延迟", "Hover expand delay"), 11);
        string[] delayLabels = Array.ConvertAll(SettingsPolicy.IslandHoverDelayOptions, ms =>
        {
            string sec = $"{ms / 1000.0:0.#}";
            return ms == 2000 ? UiText.T($"停留 {sec} 秒（默认）", $"{sec}s delay (default)") : UiText.T($"停留 {sec} 秒", $"{sec}s delay");
        });
        var delayBox = Choices(delayLabels, Math.Max(0, Array.IndexOf(SettingsPolicy.IslandHoverDelayOptions, preferences.IslandHoverDelayMs)), i =>
        {
            preferences.IslandHoverDelayMs = SettingsPolicy.IslandHoverDelayOptions[i];
            changed();
        });
        delayBox.IsEnabled = preferences.IslandAutoExpandOnHover;
        hoverBox.Click += (_, _) => { preferences.IslandAutoExpandOnHover = hoverBox.IsChecked == true; delayBox.IsEnabled = preferences.IslandAutoExpandOnHover; changed(); };

        // --- Section 2: Mini Mode ---
        Section("迷你数字模式预览与内容", "Mini mode preview & metrics");
        var miniStage = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(14, 14, 14, 14), Margin = new Thickness(0, 0, 0, 10) };
        miniStage.SetResourceReference(Border.BackgroundProperty, "SkinChart");
        miniStage.SetResourceReference(Border.BorderBrushProperty, "SkinEdge");

        var miniTile = new Border { Width = 228, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Padding = new Thickness(12, 10, 12, 6), HorizontalAlignment = HorizontalAlignment.Center };
        miniTile.SetResourceReference(Border.BackgroundProperty, "SkinPanel");
        miniTile.SetResourceReference(Border.BorderBrushProperty, "SkinEdge");
        var miniStack = new StackPanel();
        var miniCap = new TextBlock { FontSize = 9.5, FontWeight = FontWeights.SemiBold };
        miniCap.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
        var miniMain = new TextBlock { FontSize = 26, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 4) };
        miniMain.SetResourceReference(TextBlock.ForegroundProperty, "SkinText");
        var miniSubWrap = new Border { CornerRadius = new CornerRadius(3), Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(0, 0, 0, 6) };
        miniSubWrap.SetResourceReference(Border.BackgroundProperty, "SkinChart");
        var miniSub = new TextBlock { FontSize = 11 };
        miniSub.SetResourceReference(TextBlock.ForegroundProperty, "SkinText");
        miniSubWrap.Child = miniSub;
        var miniBarTrack = new Grid { Height = 3, Background = new SolidColorBrush(Color.FromRgb(37, 51, 73)), ClipToBounds = true };
        var miniBarFill = new Border { Width = 86, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(1.5) };
        miniBarFill.SetResourceReference(Border.BackgroundProperty, "SkinAccent");
        miniBarTrack.Children.Add(miniBarFill);
        miniStack.Children.Add(miniCap); miniStack.Children.Add(miniMain); miniStack.Children.Add(miniSubWrap); miniStack.Children.Add(miniBarTrack);
        miniTile.Child = miniStack;
        miniStage.Child = miniTile;
        body.Children.Add(miniStage);

        string MiniPrimaryKey() => preferences.MiniShowRecordDelta ? "task" : string.IsNullOrEmpty(preferences.MiniHistoryRange) ? "total" : preferences.MiniHistoryRange;
        void RefreshMiniPreview()
        {
            bool hide = preferences.HideAmounts;
            string pk = MiniPrimaryKey();
            miniCap.Text = pk switch
            {
                "task" => UiText.T("任务增量", "TASK DELTA"),
                "today" => UiText.T("今日增量", "TODAY DELTA"),
                "24h" => UiText.T("24小时增量", "24H DELTA"),
                "7d" => UiText.T("7天增量", "7D DELTA"),
                "month" => UiText.T("本月增量", "MONTH DELTA"),
                _ => UiText.T("本月累计", "MONTH TO DATE")
            };
            miniMain.Text = hide ? "••••" : pk switch
            {
                "task" => "+$1.80",
                "today" => "+$4.20",
                "24h" => "+$9.60",
                "7d" => "+$38.50",
                "month" => "+$253.18",
                _ => "$253.18"
            };
            miniSubWrap.Visibility = preferences.MiniDualMetrics ? Visibility.Visible : Visibility.Collapsed;
            string sk = preferences.MiniSecondaryMetric;
            miniSub.Text = sk switch
            {
                "model" => "Gemini 69%",
                "rate" => hide ? "••••/h" : "$2.40/h",
                "total" => hide ? UiText.T("本月 ••••", "MTD ••••") : UiText.T("本月 $253.18", "MTD $253.18"),
                "task" => hide ? UiText.T("任务 ••••", "Task ••••") : UiText.T("任务 +$1.80", "Task +$1.80"),
                "7d" => hide ? UiText.T("7天 ••••", "7d ••••") : UiText.T("7天 +$38.50", "7d +$38.50"),
                _ => hide ? UiText.T("今日 ••••", "Today ••••") : UiText.T("今日 +$4.20", "Today +$4.20")
            };
        }

        string[] mpKeys = { "total", "today", "24h", "7d", "month", "task" };
        string MiniPrimaryLabel(string k) => k switch
        {
            "total" => UiText.T("本月累计（总用量）", "Monthly total"),
            "task" => UiText.T("任务增量", "Task delta"),
            _ => UiText.Range(k) + UiText.T("增量", " delta")
        };
        Label(UiText.T("迷你主数字", "Mini primary metric"), 11);
        Choices(Array.ConvertAll(mpKeys, MiniPrimaryLabel), Math.Max(0, Array.IndexOf(mpKeys, MiniPrimaryKey())), i =>
        {
            string k = mpKeys[i];
            preferences.MiniShowRecordDelta = k == "task";
            preferences.MiniHistoryRange = k is "task" or "total" ? "" : k;
            RefreshMiniPreview();
            changed();
        });

        var dualBox = new CheckBox { Content = UiText.T("显示底部副指标", "Show bottom secondary metric"), IsChecked = preferences.MiniDualMetrics, Margin = new Thickness(0, 2, 0, 6) };
        dualBox.SetResourceReference(Control.ForegroundProperty, "SkinText");
        dualBox.Click += (_, _) => { preferences.MiniDualMetrics = dualBox.IsChecked == true; RefreshMiniPreview(); changed(); };
        body.Children.Add(dualBox);

        string[] msKeys = { "auto", "today", "24h", "7d", "month", "rate", "model", "total", "task" };
        string MiniSecondaryLabel(string k) => k switch
        {
            "auto" => UiText.T("自动搭配", "Automatic pairing"),
            "total" => UiText.T("本月累计", "Monthly total"),
            "task" => UiText.T("任务增量", "Task delta"),
            "rate" => UiText.T("消耗速率 ($/h)", "Burn rate ($/h)"),
            "model" => UiText.T("主力模型", "Top model"),
            _ => UiText.Range(k) + UiText.T("增量", " delta")
        };
        Label(UiText.T("迷你底部副指标", "Mini secondary metric"), 11);
        Choices(Array.ConvertAll(msKeys, MiniSecondaryLabel), Math.Max(0, Array.IndexOf(msKeys, preferences.MiniSecondaryMetric)), i =>
        {
            preferences.MiniSecondaryMetric = msKeys[i];
            preferences.MiniDualMetrics = true;
            dualBox.IsChecked = true;
            RefreshMiniPreview();
            changed();
        });

        RefreshPreviews();
        RefreshMiniPreview();
    }

    private void EnsureSkinEditor()
    {
        if (SkinEditor != null || skinEditorHost == null) return;
        DisplayArt.PrepareMatrix();
        SkinEditor = new SkinPicker(preferences, () => { appearanceChanged(); ApplySkin(); });
        skinEditorHost.Children.Add(SkinEditor);
    }
    private void CommitThreshold()
    {
        bool valid = decimal.TryParse(threshold!.Text, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out decimal value) &&
            (preferences.WarningMode == "percent" ? value >= 1 && value <= 100 : value >= .01m && value <= 1_000_000_000m);
        if (!valid) { error!.Text = UiText.T("请输入范围内的有效数字。", "Enter a valid number within the allowed range."); return; }
        if (preferences.WarningMode == "percent") preferences.WarningPercent = value; else preferences.WarningAmount = value;
        error!.Text = UiText.T("阈值已保存。", "Threshold saved."); changed();
    }
    internal void UpdateClock()
    {
        var now = DateTimeOffset.Now;
        zoneText!.Text = SystemClock.ZoneLabel(now);
        var next = HistoryRanges.Start("month", now).AddMonths(1);
        resetText!.Text = UiText.T($"下次重置：{SystemClock.Local(next):yyyy/MM/dd HH:mm}（本机时间）\n对应 UTC {next:yyyy/MM/dd HH:mm}；“今天”按本机午夜。", $"Next reset: {SystemClock.Local(next):yyyy/MM/dd HH:mm} (local)\nUTC {next:yyyy/MM/dd HH:mm}; Today starts at local midnight.");
    }
}
