using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace CopilotPulse;

internal static class InsightUi
{
    internal static TextBlock Text(string text, double size = 13) { var label = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 8) }; label.SetResourceReference(TextBlock.ForegroundProperty, "SkinText"); return label; }
    internal static Button Button(string label, Action click)
    {
        var b = new Button { Content = label, Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 5, 8, 5) };
        b.SetResourceReference(FrameworkElement.StyleProperty, "GlassButtonStyle");
        b.SetResourceReference(Control.ForegroundProperty, "SkinText"); b.SetResourceReference(Control.BackgroundProperty, "SkinHover"); b.Click += (_, _) => click(); return b;
    }
    internal static Border Card(UIElement child) { var b = new Border { Child = child, Padding = new Thickness(18), Margin = new Thickness(0, 6, 8, 10), CornerRadius = new CornerRadius(12) }; b.SetResourceReference(Border.BackgroundProperty, "SkinChart"); return b; }
    internal static void SavePng(FrameworkElement element, string path, double width = 920)
    {
        element.Measure(new Size(width, double.PositiveInfinity)); element.Arrange(new Rect(0, 0, width, element.DesiredSize.Height)); element.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width * 1.5), (int)Math.Ceiling(element.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32);
        bitmap.Render(element); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = File.Create(path); encoder.Save(output);
    }
    internal static void Export(Window owner, FrameworkElement report)
    {
        var save = new SaveFileDialog { Filter = "PNG (*.png)|*.png", FileName = "CopilotPulse-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png" };
        if (save.ShowDialog(owner) != true) return;
        try { SavePng(report, save.FileName); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MessageBox.Show(owner, UiText.T("无法写入图片，请更换保存位置。", "Cannot write image. Choose another folder.")); }
    }
    internal static StackPanel Report(string heading)
    {
        var p = new StackPanel { Margin = new Thickness(0), Background = SkinTheme.Resolve("#101D30") }; p.SetResourceReference(TextBlock.ForegroundProperty, "SkinText");
        p.Children.Add(new Border { Child = Text("Copilot Pulse · " + heading, 23), Padding = new Thickness(20) }); return p;
    }
    internal static FrameworkElement TaskReport(MeasurementTask t, IReadOnlyList<HistoryFrame> frames, DateTimeOffset now, bool anonymous)
    {
        var m = UsageInsights.Interval(t, frames, now); var p = Report(UiText.T("任务计量报告", "Task measurement report"));
        p.Children.Add(Card(Text(IntervalText(t, m, anonymous)))); var chart = new HistoryChart { Height = 250, Margin = new Thickness(18) };
        chart.SetData(m.Delta.HasValue ? HistoryMath.RecordedSeries(frames.Where(f => f.Time >= t.StartUtc && f.Time <= (t.EndUtc ?? now)).ToArray(), null) : Array.Empty<HistoryPoint>());
        p.Children.Add(chart); p.Children.Add(Card(Text(UiText.T("观测增量可用于估计单次任务花费；源页面可能延迟，非精确账单。", "Observed deltas help estimate a task's cost; delayed source readings are not exact billing."), 11))); return p;
    }
    internal static string IntervalText(MeasurementTask t, IntervalInsight m, bool anonymous = false) =>
        (anonymous ? UiText.T("匿名任务", "Anonymous task") : UiText.TaskName(t.Name)) + "\n" +
        $"{t.StartUtc.ToLocalTime():yyyy-MM-dd HH:mm} → {(t.EndUtc ?? DateTimeOffset.UtcNow).ToLocalTime():yyyy-MM-dd HH:mm}\n" +
        UiText.T($"观测增量 {Money(m.Delta)} · 持续 {m.Duration.TotalMinutes:0.#} 分钟\n单次最大变化 {Money(m.PeakChange)} · {m.Samples} 个有效采样", $"Observed delta {Money(m.Delta)} · Duration {m.Duration.TotalMinutes:0.#} min\nLargest sample change {Money(m.PeakChange)} · {m.Samples} valid samples");
    internal static string Money(decimal? n) => n.HasValue ? HistoryChart.Signed(n.Value) : "—";
}

internal sealed class InsightsWindow : Window
{
    private readonly Func<Task<IReadOnlyList<HistoryFrame>>> load;
    private readonly Func<Consumption?> consumption;
    private readonly TaskRepository? tasks;
    private readonly StackPanel forecast = new();
    private readonly StackPanel modelsPanel = new();
    private readonly StackPanel digestPanel = new();
    private readonly UtilitySkin skin;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(60) };
    private bool closed, activityLoaded, modelsLoaded, digestLoaded;
    private readonly TabControl pages = new() { Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
    private readonly StackPanel activity = new();
    private readonly Func<StackPanel, Window, Task>? loadActivity;
    internal InsightsWindow(TaskRepository? tasks, Func<Task<IReadOnlyList<HistoryFrame>>> load,
        Func<Consumption?> consumption, Func<Task<DiagnosticReport>> diagnose, int selected = 1, Func<StackPanel, Window, Task>? loadActivity = null)
    {
        this.tasks = tasks; this.load = load; this.consumption = consumption; this.loadActivity = loadActivity;
        Width = 560; Height = 610; MinWidth = 460; MinHeight = 390;
        MaxHeight = SystemParameters.WorkArea.Height - 24;
        Title = UiText.T("Copilot Pulse · 用量预估", "Copilot Pulse · Usage forecast");
        Icon = BrandIcon.Window; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), new Style(typeof(System.Windows.Controls.Primitives.ScrollBar), (Style)FindResource("GlassScrollBarStyle")));
        var root = new DockPanel { Margin = new Thickness(22) };
        var header = new DockPanel { Margin = new Thickness(0,0,0,12) };
        header.Children.Add(InsightUi.Text(UiText.T("用量预估", "Usage forecast"), 24));
        DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        var tabStyle = new Style(typeof(TabItem));
        tabStyle.Setters.Add(new Setter(Control.ForegroundProperty, SkinTheme.Resolve(SkinTheme.Current.Text)));
        tabStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 9, 12, 9)));
        tabStyle.Setters.Add(new Setter(Control.TemplateProperty, System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='TabItem'><Border x:Name='frame' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Background='{DynamicResource SkinPanel}' BorderBrush='{DynamicResource SkinEdge}' BorderThickness='1' CornerRadius='8,8,0,0' Padding='{TemplateBinding Padding}' Margin='0,0,6,0'><ContentPresenter ContentSource='Header'/></Border><ControlTemplate.Triggers><Trigger Property='IsSelected' Value='True'><Setter TargetName='frame' Property='Background' Value='{DynamicResource SkinChart}'/><Setter Property='FontWeight' Value='SemiBold'/></Trigger></ControlTemplate.Triggers></ControlTemplate>")));
        pages.Resources[typeof(TabItem)] = tabStyle;
        pages.Items.Add(new TabItem { Header = UiText.T("用量预估", "Forecast"), Content = new ScrollViewer { Content = forecast, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        pages.Items.Add(new TabItem { Header = UiText.T("月记录 / 热力图", "Months / Heatmap"), Content = new ScrollViewer { Content = activity, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        pages.Items.Add(new TabItem { Header = UiText.T("模型分布", "Models"), Content = new ScrollViewer { Content = modelsPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        pages.Items.Add(new TabItem { Header = UiText.T("AI 战报", "AI Digest"), Content = new ScrollViewer { Content = digestPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        pages.SelectedIndex = selected == 5 ? 3 : selected == 4 ? 2 : selected == 3 ? 1 : 0;
        pages.SelectionChanged += async (_, e) => { if (e.Source == pages) { await EnsureActivityAsync(); await EnsureModelsAsync(); await EnsureDigestAsync(); } };
        root.Children.Add(pages);
        skin = new UtilitySkin(this, root);
        Loaded += async (_, _) => { await ReloadAsync(); await EnsureActivityAsync(); await EnsureModelsAsync(); await EnsureDigestAsync(); timer.Start(); };
        timer.Tick += async (_, _) => await ReloadAsync();
        Closed += (_, _) => { closed = true; timer.Stop(); };
    }
    internal void SelectPage(int tab) { pages.SelectedIndex = tab == 5 ? 3 : tab == 4 ? 2 : tab == 3 ? 1 : 0; }
    private async Task EnsureDigestAsync(bool force = false)
    {
        if (closed || !IsVisible || pages.SelectedIndex != 3 || (digestLoaded && !force)) return;
        digestLoaded = true;
        IReadOnlyList<HistoryFrame> history = Array.Empty<HistoryFrame>();
        try { history = await load(); } catch (Exception) { }
        if (!closed) RenderDigest(consumption(), history);
    }
    private async Task EnsureModelsAsync(bool force = false)
    {
        if (closed || !IsVisible || pages.SelectedIndex != 2 || (modelsLoaded && !force)) return;
        modelsLoaded = true;
        IReadOnlyList<HistoryFrame> history = Array.Empty<HistoryFrame>();
        try { history = await load(); } catch (Exception) { }
        if (!closed) RenderModels(consumption(), history);
    }
    private async Task EnsureActivityAsync()
    {
        if (closed || !IsVisible || pages.SelectedIndex != 1 || activityLoaded) return;
        activityLoaded = true;
        if (loadActivity != null) await loadActivity(activity, this);
    }
#if ENABLE_REVIEW_HARNESS
    internal bool ActivityReadyForReview => activity.Children.Count >= 3;
#endif
    internal void ApplySkin() => skin.Apply();
    internal Task ReloadAsync() { if (!closed) { RenderForecast(); _ = EnsureModelsAsync(force: true); _ = EnsureDigestAsync(force: true); } return Task.CompletedTask; }
    private void RenderForecast() => RenderForecast(consumption(), DateTimeOffset.UtcNow);
#if ENABLE_REVIEW_HARNESS
    internal void ReviewForecast(Consumption value, IReadOnlyList<HistoryFrame> history, DateTimeOffset now, Preferences? settings = null) => RenderForecast(value, now, settings);
#endif
    private void RenderDigest(Consumption? value, IReadOnlyList<HistoryFrame> history)
    {
        digestPanel.Children.Clear();
        var prefs = (Owner as MainWindow)?.ForecastPreferences;
        bool hide = prefs?.HideAmounts ?? false;
        var us = CultureInfo.GetCultureInfo("en-US");
        string FmtMoney(decimal amount) => hide ? "••••" : amount.ToString("C2", us);

        string month = HistoryRanges.Period(value?.FetchedAt ?? DateTimeOffset.UtcNow);
        var taskSnapshot = tasks?.Tasks.Select(t => t.Copy()).ToArray() ?? Array.Empty<MeasurementTask>();
        decimal? budget = prefs is { WarningEnabled: true, WarningMode: "amount" } ? prefs.WarningAmount : null;
        var reportData = AiDigestService.Build(month, history, value, taskSnapshot, TimeZoneInfo.Local, budget, DateTimeOffset.UtcNow);

        var card = BuildDigestVisual(reportData, hide, FmtMoney);
        digestPanel.Children.Add(card);

        var actions = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        actions.Children.Add(InsightUi.Button(UiText.T("复制战报图片", "Copy digest image"), () =>
        {
            try
            {
                card.UpdateLayout();
                var bmp = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(card.ActualWidth * 2)), Math.Max(1, (int)Math.Ceiling(card.ActualHeight * 2)), 192, 192, PixelFormats.Pbgra32);
                bmp.Render(card);
                Clipboard.SetImage(bmp);
            }
            catch (System.Runtime.InteropServices.COMException) { }
        }));
        actions.Children.Add(InsightUi.Button(UiText.T("导出高清 PNG", "Export PNG"), () =>
        {
            var exportDoc = InsightUi.Report(UiText.T($"{reportData.Month} AI 战报", $"{reportData.Month} AI Digest"));
            exportDoc.Children.Add(BuildDigestVisual(reportData, hide, FmtMoney));
            InsightUi.Export(this, exportDoc);
        }));
        if (prefs != null)
        {
            var eq = AiDigestService.ResolveEquivalent(prefs.DigestEquivalentUnit);
            actions.Children.Add(InsightUi.Button(UiText.T($"换算：{eq.LabelZh}", $"Unit: {eq.LabelEn}"), () =>
            {
                int idx = Array.FindIndex(AiDigestService.Equivalents, e => e.Key == prefs.DigestEquivalentUnit);
                prefs.DigestEquivalentUnit = AiDigestService.Equivalents[(idx + 1) % AiDigestService.Equivalents.Length].Key;
                if (!App.Demo && !App.Smoke) Store.Write("preferences.json", prefs);
                RenderDigest(value, history);
            }));
        }
        digestPanel.Children.Add(actions);
    }

    private Border BuildDigestVisual(AiDigestReport reportData, bool hide, Func<decimal, string> fmtMoney)
    {
        var stack = new StackPanel();
        var top = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var heading = new TextBlock { Text = UiText.T($"COPILOT PULSE · {reportData.Month} 战报", $"COPILOT PULSE · {reportData.Month} DIGEST"), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = SkinTheme.Resolve(SkinTheme.Current.Accent), VerticalAlignment = VerticalAlignment.Center };
        var personaText = new TextBlock { Text = UiText.T(reportData.ChronotypeZh, reportData.ChronotypeEn), FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = SkinTheme.Resolve(SkinTheme.Current.Text) };
        var personaBadge = new Border { Background = SkinTheme.Resolve(SkinTheme.Current.Panel), BorderBrush = SkinTheme.Resolve(SkinTheme.Current.Edge), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 8, 3), Child = personaText };
        Grid.SetColumn(personaBadge, 1);
        top.Children.Add(heading); top.Children.Add(personaBadge);
        stack.Children.Add(top);

        var kpiGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 12) };
        void Kpi(string label, string val)
        {
            var inner = new StackPanel();
            var l = new TextBlock { Text = label, FontSize = 10, Foreground = SkinTheme.Resolve(SkinTheme.Current.Muted) };
            var v = new TextBlock { Text = val, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = SkinTheme.Resolve(SkinTheme.Current.Text), Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            inner.Children.Add(l); inner.Children.Add(v);
            kpiGrid.Children.Add(new Border { Background = SkinTheme.Resolve(SkinTheme.Current.Panel), BorderBrush = SkinTheme.Resolve(SkinTheme.Current.Edge), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 6, 6), Child = inner });
        }
        Kpi(UiText.T("本月累计", "Month-to-date"), fmtMoney(reportData.TotalSpend));
        Kpi(UiText.T("主力模型", "Top model"), reportData.ModelSummary?.TopModel is { } topM ? $"{topM.Name} ({topM.SharePercent:0}%)" : "—");
        Kpi(UiText.T("最高单日", "Peak day"), reportData.PeakDay.HasValue ? $"{reportData.PeakDay.Value:MM/dd} · {fmtMoney(reportData.PeakDayDelta ?? 0m)}" : "—");
        Kpi(UiText.T("活跃与任务", "Active & tasks"), UiText.T($"{reportData.ActiveDays} 天 · {reportData.CompletedTasks} 个任务", $"{reportData.ActiveDays}d · {reportData.CompletedTasks} tasks"));
        stack.Children.Add(kpiGrid);

        var rhythmHeader = new Grid { Margin = new Thickness(0, 2, 0, 6) };
        rhythmHeader.Children.Add(new TextBlock { Text = UiText.T("24 小时 AI 编程生物钟", "24-hour coding rhythm"), FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = SkinTheme.Resolve(SkinTheme.Current.Text) });
        string peakHourLabel = reportData.PeakHour.HasValue ? UiText.T($"峰值 {reportData.PeakHour.Value:00}:00", $"Peak {reportData.PeakHour.Value:00}:00") : "—";
        rhythmHeader.Children.Add(new TextBlock { Text = peakHourLabel, FontSize = 10, Foreground = SkinTheme.Resolve(SkinTheme.Current.Accent), HorizontalAlignment = HorizontalAlignment.Right });
        stack.Children.Add(rhythmHeader);

        decimal maxHour = Math.Max(0.01m, reportData.HourlySpend.Max());
        var barsGrid = new Grid { Height = 46, Margin = new Thickness(0, 0, 0, 4) };
        for (int h = 0; h < 24; h++)
        {
            barsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            double ratio = (double)(reportData.HourlySpend[h] / maxHour);
            double barH = reportData.HourlySpend[h] > 0 ? Math.Max(4, 42 * ratio) : 2;
            bool isPeak = reportData.PeakHour == h && reportData.HourlySpend[h] > 0;
            var bar = new Border
            {
                Height = barH,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(1, 0, 1, 0),
                CornerRadius = new CornerRadius(2, 2, 0, 0),
                Background = SkinTheme.Resolve(isPeak ? SkinTheme.Current.Accent : reportData.HourlySpend[h] > 0 ? SkinTheme.Current.Secondary : SkinTheme.Current.Edge),
                ToolTip = $"{h:00}:00 · {fmtMoney(reportData.HourlySpend[h])}"
            };
            Grid.SetColumn(bar, h);
            barsGrid.Children.Add(bar);
        }
        stack.Children.Add(barsGrid);
        var hourAxis = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        hourAxis.Children.Add(new TextBlock { Text = "00:00", FontSize = 9, Foreground = SkinTheme.Resolve(SkinTheme.Current.Faint), HorizontalAlignment = HorizontalAlignment.Left });
        hourAxis.Children.Add(new TextBlock { Text = "12:00", FontSize = 9, Foreground = SkinTheme.Resolve(SkinTheme.Current.Faint), HorizontalAlignment = HorizontalAlignment.Center });
        hourAxis.Children.Add(new TextBlock { Text = "23:00", FontSize = 9, Foreground = SkinTheme.Resolve(SkinTheme.Current.Faint), HorizontalAlignment = HorizontalAlignment.Right });
        stack.Children.Add(hourAxis);

        if (reportData.ModelSummary != null)
        {
            var modelRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            modelRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            modelRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var miniDonut = new ModelDonutChart { Width = 96, Height = 96, Margin = new Thickness(0, 0, 14, 0) };
            miniDonut.SetData(reportData.ModelSummary, hide);
            modelRow.Children.Add(miniDonut);
            var topList = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(topList, 1);
            foreach (var item in reportData.ModelSummary.Items.Take(3))
            {
                topList.Children.Add(new TextBlock
                {
                    Text = $"● {item.Name} · {item.SharePercent:0.0}% · {fmtMoney(item.Cost)}",
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 0, 4),
                    Foreground = SkinTheme.Resolve(SkinTheme.Current.Text)
                });
            }
            modelRow.Children.Add(topList);
            stack.Children.Add(modelRow);
        }

        string eqKey = (Owner as MainWindow)?.ForecastPreferences.DigestEquivalentUnit ?? "latte";
        var eqInfo = AiDigestService.ResolveEquivalent(eqKey);
        double eqCount = AiDigestService.ComputeEquivalentCount(reportData.TotalSpend, eqKey);
        string funText = hide
            ? UiText.T($"活跃日均 •••• · 已开启金额隐私保护", $"Daily avg •••• · Privacy protection active")
            : UiText.T($"活跃日均 {fmtMoney(reportData.DailyAverage)} · 本月约等于 {eqCount:0.#} {eqInfo.LabelZh}",
                       $"Active daily avg {fmtMoney(reportData.DailyAverage)} · ≈ {eqCount:0.#} {eqInfo.LabelEn}");
        stack.Children.Add(new TextBlock { Text = funText, FontSize = 10.5, Foreground = SkinTheme.Resolve(SkinTheme.Current.Muted), TextWrapping = TextWrapping.Wrap });

        if (reportData.Badges is { Count: > 0 })
        {
            var badgeWrap = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            foreach (var b in reportData.Badges)
            {
                var pillText = new TextBlock
                {
                    Text = $"{b.Icon} {UiText.T(b.TitleZh, b.TitleEn)}",
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = SkinTheme.Resolve(SkinTheme.Current.Text)
                };
                badgeWrap.Children.Add(new Border
                {
                    Background = SkinTheme.Resolve(SkinTheme.Current.Panel),
                    BorderBrush = SkinTheme.Resolve(SkinTheme.Current.Edge),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(8, 3, 8, 3),
                    Margin = new Thickness(0, 0, 6, 6),
                    ToolTip = UiText.T(b.DetailZh, b.DetailEn),
                    Child = pillText
                });
            }
            stack.Children.Add(badgeWrap);
        }

        return new Border
        {
            Child = stack,
            Background = SkinTheme.Resolve(SkinTheme.Current.Chart),
            BorderBrush = SkinTheme.Resolve(SkinTheme.Current.Edge),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 4, 4, 6)
        };
    }

    private void RenderModels(Consumption? value, IReadOnlyList<HistoryFrame> history)
    {
        modelsPanel.Children.Clear();
        bool hide = (Owner as MainWindow)?.ForecastPreferences.HideAmounts ?? false;
        var us = CultureInfo.GetCultureInfo("en-US");
        string FmtMoney(decimal amount) => hide ? "••••" : amount.ToString("C2", us);
        var summary = ModelSpendAnalytics.Summarize(value, history);
        if (summary == null)
        {
            modelsPanel.Children.Add(InsightUi.Card(InsightUi.Text(
                UiText.T("当前源页面未提供模型分类数据。请确认网页已加载 GitHub Copilot spend 区块后刷新。",
                         "Model breakdown is not available on the current source reading. Refresh after the GitHub Copilot spend card loads."), 13)));
            return;
        }

        var hero = new Grid();
        hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var donut = new ModelDonutChart { Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };
        donut.SetData(summary, hide);
        hero.Children.Add(donut);

        var stats = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(stats, 1);

        void StatRow(string label, string val, string? colorHex = null)
        {
            var row = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            var lbl = new TextBlock { Text = label, FontSize = 11 };
            lbl.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
            var v = new TextBlock { Text = val, FontSize = 17, FontWeight = FontWeights.SemiBold };
            if (colorHex != null) v.Foreground = SkinTheme.Resolve(colorHex);
            else v.SetResourceReference(TextBlock.ForegroundProperty, "SkinText");
            row.Children.Add(lbl);
            row.Children.Add(v);
            stats.Children.Add(row);
        }

        StatRow(UiText.T("实时本月总额", "Live month-to-date total"), FmtMoney(summary.LiveTotal));
        string cov = summary.CoveragePercent.HasValue ? $"{summary.CoveragePercent.Value:0.0}%" : "—";
        StatRow(UiText.T("前日已归因模型合计", "Prior-day attributed sum"), $"{FmtMoney(summary.AttributedTotal)} ({cov})", SkinTheme.Current.Accent);
        string unattributedText = hide ? "••••" : summary.UnattributedDelta >= 0 ? "+" + summary.UnattributedDelta.ToString("C2", us) : HistoryChart.Signed(summary.UnattributedDelta);
        StatRow(UiText.T("今日 / 未归因差额", "Today / unattributed delta"), unattributedText);

        string badgeNote = string.Join(" · ", new[]
        {
            summary.PriorDay ? UiText.T("T-1 前一日数据", "Prior-day data") : "",
            summary.PartialCoverage ? UiText.T("部分覆盖", "Partial coverage") : "",
            !string.IsNullOrWhiteSpace(summary.DataRetrievedLabel) ? summary.DataRetrievedLabel : ""
        }.Where(s => !string.IsNullOrEmpty(s)));
        if (!string.IsNullOrEmpty(badgeNote))
        {
            var note = new TextBlock { Text = badgeNote, FontSize = 10, TextWrapping = TextWrapping.Wrap };
            note.SetResourceReference(TextBlock.ForegroundProperty, "SkinFaint");
            stats.Children.Add(note);
        }
        hero.Children.Add(stats);
        modelsPanel.Children.Add(InsightUi.Card(hero));

        var shifts = ModelSpendAnalytics.ComputeShareShifts(value, history, 7);
        if (shifts.Count > 0)
        {
            string shiftText = string.Join(" · ", shifts.Select(s => $"{s.Name} {(s.DeltaSharePercent >= 0 ? "+" : "")}{s.DeltaSharePercent:0.0}% {(s.DeltaSharePercent >= 0 ? "↑" : "↓")}"));
            var shiftBlock = new TextBlock
            {
                Text = UiText.T($"近 7 天主力变化：{shiftText}", $"7-day share shift: {shiftText}"),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = SkinTheme.Resolve(SkinTheme.Current.Accent),
                TextWrapping = TextWrapping.Wrap
            };
            modelsPanel.Children.Add(InsightUi.Card(shiftBlock));
        }

        var listCard = new StackPanel();
        var listTitle = InsightUi.Text(UiText.T("模型分类明细", "Model spend breakdown"), 14);
        listTitle.FontWeight = FontWeights.SemiBold;
        listTitle.Margin = new Thickness(0, 0, 0, 10);
        listCard.Children.Add(listTitle);

        foreach (var item in summary.Items)
        {
            var block = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var dot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = SkinTheme.Resolve(item.ColorHex), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            var name = new TextBlock { Text = item.Name, FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            name.SetResourceReference(TextBlock.ForegroundProperty, "SkinText");
            Grid.SetColumn(name, 1);

            var share = new TextBlock { Text = $"{item.SharePercent:0.0}%", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 10, 0) };
            share.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
            Grid.SetColumn(share, 2);

            var cost = new TextBlock { Text = FmtMoney(item.Cost), FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            cost.SetResourceReference(TextBlock.ForegroundProperty, "SkinText");
            Grid.SetColumn(cost, 3);

            top.Children.Add(dot); top.Children.Add(name); top.Children.Add(share); top.Children.Add(cost);
            block.Children.Add(top);

            var barGrid = new Grid { Height = 5, Margin = new Thickness(0, 5, 0, 0) };
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.01, item.SharePercent), GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.01, 100.0 - item.SharePercent), GridUnitType.Star) });
            var fill = new Border { Background = SkinTheme.Resolve(item.ColorHex), CornerRadius = new CornerRadius(2.5) };
            barGrid.Children.Add(fill);
            var barBg = new Border { Background = SkinTheme.Resolve(SkinTheme.Current.Panel), CornerRadius = new CornerRadius(2.5), Child = barGrid };
            block.Children.Add(barBg);

            if (item.DeltaFromPrevious.HasValue && item.DeltaFromPrevious.Value != 0)
            {
                string deltaStr = hide ? "••••" : HistoryChart.Signed(item.DeltaFromPrevious.Value);
                var deltaText = new TextBlock
                {
                    Text = UiText.T($"较上次快照 {deltaStr}", $"Since prior snapshot {deltaStr}"),
                    FontSize = 10,
                    Margin = new Thickness(0, 3, 0, 0),
                    Foreground = SkinTheme.Resolve(item.DeltaFromPrevious.Value > 0 ? SkinTheme.Current.Accent : SkinTheme.Current.Muted)
                };
                block.Children.Add(deltaText);
            }
            listCard.Children.Add(block);
        }
        modelsPanel.Children.Add(InsightUi.Card(listCard));

        var actions = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        actions.Children.Add(InsightUi.Button(UiText.T("打开 My AI Spend ↗", "Open My AI Spend ↗"), () =>
        {
            try { Process.Start(new ProcessStartInfo(ModelSpendAnalytics.MyAiSpendUrl) { UseShellExecute = true }); } catch (Exception) { }
        }));
        actions.Children.Add(InsightUi.Button(UiText.T("导出模型报告 PNG", "Export model report PNG"), () =>
        {
            var report = InsightUi.Report(UiText.T("模型分布报告", "Model spend report"));
            var exportDonut = new ModelDonutChart { Margin = new Thickness(0, 0, 18, 0) };
            exportDonut.SetData(summary, hide);
            var exportHero = new StackPanel { Orientation = Orientation.Horizontal };
            exportHero.Children.Add(exportDonut);
            exportHero.Children.Add(InsightUi.Text(UiText.T(
                $"实时总额 {FmtMoney(summary.LiveTotal)}\n前日已归因 {FmtMoney(summary.AttributedTotal)} ({cov})\n主力模型 {summary.TopModel?.Name ?? "—"}",
                $"Live total {FmtMoney(summary.LiveTotal)}\nPrior-day attributed {FmtMoney(summary.AttributedTotal)} ({cov})\nTop model {summary.TopModel?.Name ?? "—"}"), 13));
            report.Children.Add(InsightUi.Card(exportHero));
            foreach (var item in summary.Items)
            {
                report.Children.Add(InsightUi.Text($"● {item.Name}   {item.SharePercent:0.0}%   {FmtMoney(item.Cost)}", 13));
            }
            InsightUi.Export(this, report);
        }));
        modelsPanel.Children.Add(actions);
    }

    private void RenderForecast(Consumption? value, DateTimeOffset now, Preferences? settings = null)
    {
        forecast.Children.Clear();
        var reset = HistoryRanges.Start("month", now).AddMonths(1);
        forecast.Children.Add(InsightUi.Text(UiText.T("Overall · 本月用量预估", "Overall · Monthly usage forecast"), 21));
        forecast.Children.Add(InsightUi.Text(UiText.T($"距重置 {(reset-now).TotalDays:0.0} 天 · 本机 {reset.ToLocalTime():MM/dd HH:mm}（UTC {reset:MM/dd HH:mm}）", $"{(reset-now).TotalDays:0.0} days to reset · Local {reset.ToLocalTime():MM/dd HH:mm} (UTC {reset:MM/dd HH:mm})"), 12));
        if (value?.Ok != true) { forecast.Children.Add(InsightUi.Text(UiText.T("没有有效源读数，请先登录并采样。", "No valid source reading. Sign in and refresh the source."))); return; }
        int cadence = Owner is MainWindow main ? main.ForecastRefreshSeconds : 60;
        var f = QuotaForecasting.MonthlyOverall(value, now, cadence, settings ?? (Owner as MainWindow)?.ForecastPreferences);
        var panel = new StackPanel();
        if (f.State != ForecastState.Ready)
        {
            panel.Children.Add(InsightUi.Text(UiText.T("预测暂不可用", "Forecast unavailable"), 24));
            var warning = InsightUi.Text(f.State == ForecastState.Insufficient
                ? UiText.T("UTC 配额月刚开始，请等待下次采样。", "The UTC quota month just started. Wait for the next sample.") : ForecastReason(f.State), 13);
            warning.Foreground = Brushes.Khaki; panel.Children.Add(warning);
        }
        else
        {
            panel.Children.Add(InsightUi.Text(UiText.T("预计月末累计用量", "Projected month-end usage"), 12));
            var projected = InsightUi.Text($"≈ ${f.ProjectedCost:N2}", 36); projected.FontWeight = FontWeights.SemiBold; panel.Children.Add(projected);
            string risk = f.UsesAlertThreshold ? f.Exhausted ? UiText.T("已达到提醒阈值", "Alert threshold reached")
                : f.DepletesBeforeReset == true ? UiText.T($"按本月平均速度预计达到提醒阈值 · {f.Depletion!.Value.ToLocalTime():MM/dd HH:mm}", $"Expected to reach alert threshold at the monthly average rate · {f.Depletion!.Value.ToLocalTime():MM/dd HH:mm}")
                : f.DepletesBeforeReset == false ? UiText.T("按本月平均速度，月末预计不超出提醒阈值", "Month-end usage is expected to stay below the alert threshold")
                : UiText.T("已读取百分比阈值；页面缺少数值额度，无法换算 Overall 金额，请设置金额阈值。", "Percentage threshold loaded; source limits are missing. Set an amount threshold for Overall.")
                : f.Exhausted ? UiText.T("总体额度已耗尽", "Overall quota exhausted")
                : f.DepletesBeforeReset == true ? UiText.T($"按本月平均速度会耗尽 · 预计 {f.Depletion!.Value.ToLocalTime():MM/dd HH:mm}", $"Will run out at the monthly average rate · Estimated {f.Depletion!.Value.ToLocalTime():MM/dd HH:mm}")
                : f.DepletesBeforeReset == false ? UiText.T("按本月平均速度，重置前不会耗尽", "Not expected to run out before reset at the monthly average rate")
                : UiText.T("总体额度未提供，无法判断是否耗尽", "Overall quota unavailable; depletion cannot be determined");
            var status = InsightUi.Text(risk, 17); status.FontWeight = FontWeights.SemiBold;
            status.Foreground = f.DepletesBeforeReset == true ? Brushes.Salmon : f.DepletesBeforeReset == false ? Brushes.LightGreen : Brushes.Khaki; panel.Children.Add(status);
            if (f.RemainingPercent.HasValue)
            {
                panel.Children.Add(new ProgressBar { Minimum = 0, Maximum = 100, Value = (double)(100 - f.RemainingPercent.Value), Height = 7,
                    Margin = new Thickness(0,8,0,10), Foreground = f.DepletesBeforeReset == true ? Brushes.Salmon : Brushes.MediumSeaGreen, Background = Brushes.DimGray });
                panel.Children.Add(InsightUi.Text(f.UsesAlertThreshold
                    ? UiText.T($"提醒阈值 ${f.Target:N2} · 已达 {(f.Target > 0 ? value.Total/f.Target.Value*100 : 100):0.##}% · 距阈值 ${f.Remaining:N2}", $"Alert threshold ${f.Target:N2} · {(f.Target > 0 ? value.Total/f.Target.Value*100 : 100):0.##}% reached · ${f.Remaining:N2} to threshold")
                    : UiText.T($"已用 {100-f.RemainingPercent.Value:0.##}% · 剩余 ${f.Remaining:N2} · 额度按页面数值上限合计", $"Used {100-f.RemainingPercent.Value:0.##}% · Remaining ${f.Remaining:N2} · Quota sums explicit source limits"), 11));
            }
            var effectivePrefs = settings ?? (Owner as MainWindow)?.ForecastPreferences ?? new Preferences();
            var pacing = QuotaForecasting.PacingWithDefault(value, effectivePrefs, now);
            if (pacing != null)
            {
                panel.Children.Add(InsightUi.Text(UiText.T(
                    $"本月时间进度 {pacing.ElapsedRatio * 100:0.#}% · 金额进度 {pacing.UsedRatio * 100:0.#}% · 剩余日均可用 ${pacing.DailyAllowanceRemaining:N2}",
                    $"Month elapsed {pacing.ElapsedRatio * 100:0.#}% · Budget used {pacing.UsedRatio * 100:0.#}% · ${pacing.DailyAllowanceRemaining:N2}/day remaining"), 11));
            }
            panel.Children.Add(InsightUi.Text(UiText.T($"本月累计 ${value.Total:N2} · 日均 ${f.Rate!.PerHour*24:N2}", $"Month-to-date ${value.Total:N2} · Daily average ${f.Rate!.PerHour*24:N2}"), 12));
            panel.Children.Add(InsightUi.Text(UiText.T("计算：本月累计 ÷ 本月已过时间 × 本月总时长。按 UTC 配额月计算，无需历史采样。", "Calculation: month-to-date total ÷ elapsed month × full month. Uses the UTC quota month; no history required."), 11));
        }
        panel.Children.Add(InsightUi.Text(UiText.T($"源读数：{value.FetchedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss} · 页面数据可能延迟，预测仅供参考。", $"Source reading: {value.FetchedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss} · Source data may lag; estimates are indicative."), 11));
        forecast.Children.Add(InsightUi.Card(panel));
    }
#if ENABLE_REVIEW_HARNESS
    internal string ForecastReviewText()
    {
        var texts = new List<string>();
        void Walk(UIElement e)
        {
            if (e is TextBlock t) texts.Add(t.Text);
            if (e is Panel p) foreach (UIElement child in p.Children) Walk(child);
            if (e is Border b && b.Child != null) Walk(b.Child);
        }
        Walk(forecast); return string.Join("\n", texts);
    }
#endif
    private static string ForecastReason(ForecastState state) => state switch
    {
        ForecastState.InvalidReading => UiText.T("源时间或数值无效，已暂停预测；请检查系统时钟并重新采样。", "Invalid source time or values. Prediction paused; check the system clock and refresh."),
        ForecastState.WrongMonth => UiText.T("读数不属于当前 UTC 配额月，已暂停预测；请立即采样。", "Reading is outside this UTC quota month. Prediction paused; refresh the source."),
        ForecastState.Stale => UiText.T("源读数已延迟，已暂停预测。请使用主界面刷新按钮更新数据。", "Source reading is stale. Prediction paused. Refresh the source from the main panel."),
        ForecastState.MissingAccount => UiText.T("所选覆盖内有账户缺失，无法比较。请选择更短区间或继续采样。", "Account missing within selected coverage. Choose a shorter range or collect more samples."),
        ForecastState.Correction => UiText.T("所选覆盖内有金额下调，已暂停外推，避免把数据修正当成消耗。", "Downward correction within selected coverage. Extrapolation paused to avoid treating corrections as usage."),
        _ => UiText.T("所选区间内读数不足：至少需要两次可比较读数，跨度不少于一分钟。", "Insufficient coverage: at least two comparable readings spanning one minute are required.")
    };

}
