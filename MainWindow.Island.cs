using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace CopilotPulse;

public partial class MainWindow
{
    private readonly DispatcherTimer islandOpenTimer = new() { Interval = TimeSpan.FromMilliseconds(2000) };
    private readonly DispatcherTimer islandCloseTimer = new() { Interval = TimeSpan.FromMilliseconds(260) };
    private bool islandTimersWired;
    private int islandPulseSequence;
    private bool islandGlowAnimating;
    private bool islandPointerDown, islandDragged;
    private Point islandDownScreen;
    private bool islandDrawerAbove;
    private double islandCollapsedTop = double.NaN;
    private double islandCollapsedHeight = 48.0;

    private void EnsureIslandTimers()
    {
        if (islandTimersWired) return;
        islandTimersWired = true;
        islandOpenTimer.Tick += (_, _) => { islandOpenTimer.Stop(); SetIslandDrawerOpen(true); };
        islandCloseTimer.Tick += (_, _) => { islandCloseTimer.Stop(); SetIslandDrawerOpen(false); };
    }

    private void PositionIslandAtTop(bool forceCenter = false)
    {
        if (!IsLoaded) return;
        try
        {
            if (!forceCenter && HasSavedPosition(preferences.IslandLeft, preferences.IslandTop))
            {
                automaticMove = true;
                Left = preferences.IslandLeft;
                Top = preferences.IslandTop;
                automaticMove = false;
                untuckedLeft = Left;
                KeepOnCurrentScreen();
                return;
            }
            var area = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
            var dpi = VisualTreeHelper.GetDpi(this);
            double widthDip = Width;
            automaticMove = true;
            Left = area.Left / dpi.DpiScaleX + (area.Width / dpi.DpiScaleX - widthDip) / 2.0;
            Top = area.Top / dpi.DpiScaleY + 6;
            automaticMove = false;
            untuckedLeft = Left;
            if (!App.Demo && !App.Smoke) { preferences.IslandLeft = Left; preferences.IslandTop = Top; }
        }
        catch (InvalidOperationException) { }
    }

    private void PulseIslandChange(decimal delta)
    {
        if (!IsInitialized || preferences.DisplayMode != "island") return;
        int seq = ++islandPulseSequence;
        IslandPulseText.Text = "+" + delta.ToString("C2", Us);
        IslandPulseBadge.Visibility = Visibility.Visible;
        IslandPulseBadge.BeginAnimation(OpacityProperty, null);
        IslandPulseBadge.Opacity = 0;
        IslandPill.BorderBrush = Brush(SkinTheme.Current.Accent);

        var sb = new System.Windows.Media.Animation.Storyboard();
        var fadeIn = new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180));
        var hold = new System.Windows.Media.Animation.DoubleAnimation(1, 1, TimeSpan.FromMilliseconds(2200)) { BeginTime = TimeSpan.FromMilliseconds(180) };
        var fadeOut = new System.Windows.Media.Animation.DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(350)) { BeginTime = TimeSpan.FromMilliseconds(2380) };
        System.Windows.Media.Animation.Storyboard.SetTarget(fadeIn, IslandPulseBadge);
        System.Windows.Media.Animation.Storyboard.SetTargetProperty(fadeIn, new PropertyPath(UIElement.OpacityProperty));
        System.Windows.Media.Animation.Storyboard.SetTarget(hold, IslandPulseBadge);
        System.Windows.Media.Animation.Storyboard.SetTargetProperty(hold, new PropertyPath(UIElement.OpacityProperty));
        System.Windows.Media.Animation.Storyboard.SetTarget(fadeOut, IslandPulseBadge);
        System.Windows.Media.Animation.Storyboard.SetTargetProperty(fadeOut, new PropertyPath(UIElement.OpacityProperty));
        sb.Children.Add(fadeIn); sb.Children.Add(hold); sb.Children.Add(fadeOut);
        sb.Completed += (_, _) =>
        {
            if (seq != islandPulseSequence) return;
            IslandPulseBadge.Visibility = Visibility.Collapsed;
            IslandPulseBadge.Opacity = 0;
            IslandPill.SetResourceReference(Border.BorderBrushProperty, "SkinEdge");
        };
        System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(sb, preferences.AnimationFps);
        sb.Begin();
    }

    private (double Top, double Bottom) GetIslandWorkAreaVerticalBounds()
    {
        try
        {
            var area = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
            var dpi = VisualTreeHelper.GetDpi(this);
            return (area.Top / dpi.DpiScaleY, area.Bottom / dpi.DpiScaleY);
        }
        catch (InvalidOperationException)
        {
            var wa = SystemParameters.WorkArea;
            return (wa.Top, wa.Bottom);
        }
    }

    private void SetIslandDrawerOpen(bool open)
    {
        if (preferences.DisplayMode != "island") return;
        if (open)
        {
            if (IslandDrawer.Visibility == Visibility.Visible)
            {
                BuildIslandDrawerBody();
                if (islandDrawerAbove && !double.IsNaN(islandCollapsedTop))
                {
                    UpdateLayout();
                    var (workTop, _) = GetIslandWorkAreaVerticalBounds();
                    double growth = Math.Max(0, ActualHeight - islandCollapsedHeight);
                    automaticMove = true;
                    Top = Math.Max(workTop, islandCollapsedTop - growth);
                    automaticMove = false;
                }
                return;
            }

            islandCollapsedTop = Top;
            islandCollapsedHeight = ActualHeight > 0 ? ActualHeight : 48.0;
            BuildIslandDrawerBody();
            double drawerWidth = IslandDrawer.Width > 0 ? IslandDrawer.Width : 364.0;
            IslandDrawer.Measure(new Size(drawerWidth, double.PositiveInfinity));
            double drawerHeight = IslandDrawer.DesiredSize.Height > 0 ? IslandDrawer.DesiredSize.Height : 300.0;
            var (waTop, waBottom) = GetIslandWorkAreaVerticalBounds();
            bool openAbove = SettingsPolicy.ShouldOpenIslandDrawerAbove(islandCollapsedTop, islandCollapsedHeight, drawerHeight, waTop, waBottom);
            islandDrawerAbove = openAbove;

            if (openAbove)
            {
                IslandDrawer.VerticalAlignment = VerticalAlignment.Top;
                IslandDrawer.Margin = new Thickness(0, 4, 0, 42);
                IslandPillWrap.VerticalAlignment = VerticalAlignment.Bottom;
                IslandPillWrap.Margin = new Thickness(0, 0, 0, 0);
                IslandDrawer.Visibility = Visibility.Visible;
                UpdateLayout();
                double growth = Math.Max(0, ActualHeight - islandCollapsedHeight);
                automaticMove = true;
                Top = Math.Max(waTop, islandCollapsedTop - growth);
                automaticMove = false;
            }
            else
            {
                IslandPillWrap.VerticalAlignment = VerticalAlignment.Top;
                IslandPillWrap.Margin = new Thickness(0, 4, 0, 0);
                IslandDrawer.VerticalAlignment = VerticalAlignment.Top;
                IslandDrawer.Margin = new Thickness(0, 42, 0, 0);
                IslandDrawer.Visibility = Visibility.Visible;
            }
        }
        else
        {
            IslandPillWrap.VerticalAlignment = VerticalAlignment.Top;
            IslandPillWrap.Margin = new Thickness(0, 4, 0, 0);
            IslandDrawer.VerticalAlignment = VerticalAlignment.Top;
            IslandDrawer.Margin = new Thickness(0, 42, 0, 0);
            IslandDrawer.Visibility = Visibility.Collapsed;
            if (islandDrawerAbove && !double.IsNaN(islandCollapsedTop))
            {
                automaticMove = true;
                Top = islandCollapsedTop;
                automaticMove = false;
            }
            islandDrawerAbove = false;
            islandCollapsedTop = double.NaN;
        }
    }

    private string FormatIslandDelta(string prefixZh, string prefixEn, decimal? value)
    {
        string prefix = UiText.T(prefixZh, prefixEn);
        if (preferences.HideAmounts) return prefix + "••••";
        return value.HasValue ? prefix + HistoryChart.Signed(value.Value) : prefix + "—";
    }

    private string FormatIslandPrimary()
    {
        if (data == null && preferences.IslandPrimaryMetric == "total") return UiText.T("未同步", "—");
        return preferences.IslandPrimaryMetric switch
        {
            "today" => FormatIslandDelta("今 ", "Today ", miniTodayDelta),
            "7d" => FormatIslandDelta("7天 ", "7d ", mini7dDelta),
            "task" => HasActiveMeasurement ? FormatIslandDelta("任务 ", "Task ", miniBaselineDelta) : Money(data?.Total ?? 0m),
            _ => data == null ? UiText.T("未同步", "—") : Money(data.Total)
        };
    }

    private (string EffectiveKey, string? Text) FormatIslandSlot(string key)
    {
        if (key == "none") return ("none", null);
        if (key == "auto")
        {
            if (!preferences.HideAmounts && recentBurnRatePerHour.HasValue && recentBurnRatePerHour.Value > 0)
                return ("rate", $"${recentBurnRatePerHour.Value:0.00}/h");
            if (miniTodayDelta.HasValue)
                return ("today", FormatIslandDelta("今 ", "Today ", miniTodayDelta));
            return ("auto", null);
        }
        switch (key)
        {
            case "model":
                var top = ModelSpendAnalytics.Summarize(data)?.TopModel;
                return top != null ? ("model", $"{top.Name} {top.SharePercent:0}%") : ("model", null);
            case "today":
                return ("today", FormatIslandDelta("今 ", "Today ", miniTodayDelta));
            case "7d":
                return ("7d", FormatIslandDelta("7天 ", "7d ", mini7dDelta));
            case "budget":
                if (data?.Ok != true) return ("budget", null);
                var pacing = QuotaForecasting.PacingWithDefault(data, preferences, DateTimeOffset.UtcNow);
                if (pacing != null) return ("budget", UiText.T($"预算 {pacing.UsedRatio * 100:0}%", $"Budget {pacing.UsedRatio * 100:0}%"));
                var maxPct = data.Accounts.Select(SettingsPolicy.QuotaPercent).Where(p => p.HasValue).Select(p => p!.Value).DefaultIfEmpty(0m).Max();
                return maxPct > 0m ? ("budget", UiText.T($"配额 {maxPct:0.#}%", $"Quota {maxPct:0.#}%")) : ("budget", null);
            case "rate":
                if (preferences.HideAmounts) return ("rate", "••••/h");
                return recentBurnRatePerHour.HasValue ? ("rate", $"${recentBurnRatePerHour.Value:0.00}/h") : ("rate", null);
            case "task":
                return HasActiveMeasurement ? ("task", FormatIslandDelta("任务 ", "Task ", miniBaselineDelta)) : ("task", null);
            default:
                return (key, null);
        }
    }

    private void RefreshIslandView()
    {
        if (!IsInitialized) return;
        string effective = paused ? "paused" : status;
        IslandDot.Fill = Brush(effective switch
        {
            "live" or "demo" => SkinTheme.Current.Accent,
            "syncing" => "#79B8F7",
            "paused" => SkinTheme.Current.Faint,
            "login" or "runtime" or "network" or "layout" => "#F09380",
            _ => "#E1B663"
        });
        IslandAmount.Text = FormatIslandPrimary();

        var (slot2Key, slot2Text) = FormatIslandSlot(preferences.IslandSlot2);
        if (!string.IsNullOrEmpty(slot2Text))
        {
            IslandModel.Text = slot2Text;
            IslandModel.Visibility = Visibility.Visible;
            IslandModelSep.Visibility = Visibility.Visible;
        }
        else
        {
            IslandModel.Visibility = Visibility.Collapsed;
            IslandModelSep.Visibility = Visibility.Collapsed;
        }

        var (slot3Key, slot3Text) = FormatIslandSlot(preferences.IslandSlot3);
        if (!string.IsNullOrEmpty(slot3Text) && slot3Key != slot2Key)
        {
            IslandRate.Text = slot3Text;
            IslandRate.Visibility = Visibility.Visible;
            IslandRateSep.Visibility = Visibility.Visible;
        }
        else
        {
            IslandRate.Visibility = Visibility.Collapsed;
            IslandRateSep.Visibility = Visibility.Collapsed;
        }

        if (IslandDrawer.Visibility == Visibility.Visible)
            BuildIslandDrawerBody();
        RefreshIslandGlowRing();
    }

    private void RefreshIslandGlowRing()
    {
        if (!IsInitialized) return;
        if (!preferences.IslandGlowRing)
        {
            IslandGlowHalo.BeginAnimation(OpacityProperty, null);
            IslandGlowHalo.SetMotion(false, preferences.AnimationFps);
            islandGlowAnimating = false;
            IslandGlowHalo.Visibility = Visibility.Collapsed;
            return;
        }
        IslandGlowHalo.Visibility = Visibility.Visible;
        var pacing = QuotaForecasting.PacingWithDefault(data, preferences, DateTimeOffset.UtcNow);
        double ratio = pacing != null ? Math.Clamp((double)pacing.UsedRatio, 0.0, 1.0) : 0.0;

        var primaryColor = ((SolidColorBrush)Brush(SkinTheme.Current.Accent)).Color;
        var secondaryColor = ((SolidColorBrush)Brush(SkinTheme.Current.Secondary)).Color;
        var edgeColor = ((SolidColorBrush)Brush(SkinTheme.Current.Edge)).Color;
        IslandGlowHalo.SetState(ratio, primaryColor, secondaryColor, edgeColor);
        bool hasGlowShadow = IslandGlowHalo.Effect != null;
        if (hasGlowShadow) IslandGlowShadow.Color = primaryColor;

        bool isVisibleIsland = IsVisible && preferences.DisplayMode == "island" && !PlatformRuntime.SessionLocked;
        bool animateGlow = isVisibleIsland && !preferences.ReduceMotion && SkinTheme.Current.Id != "eink" && SystemParameters.ClientAreaAnimation;
        bool softwareRender = RenderOptions.ProcessRenderMode == System.Windows.Interop.RenderMode.SoftwareOnly;
        int gpuFps = softwareRender ? 20 : (PlatformRuntime.CurrentPower().OnBattery ? 30 : 60);
        IslandGlowHalo.SetMotion(animateGlow, gpuFps);
        if (hasGlowShadow) IslandGlowShadow.BlurRadius = 12;
        if (animateGlow)
        {
            if (!islandGlowAnimating)
            {
                islandGlowAnimating = true;
                var pulse = new System.Windows.Media.Animation.DoubleAnimation(0.68, 1.0, TimeSpan.FromMilliseconds(1800))
                {
                    AutoReverse = true,
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
                };
                System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(pulse, gpuFps);
                IslandGlowHalo.BeginAnimation(OpacityProperty, pulse);

                if (hasGlowShadow)
                {
                    var shadowPulse = new System.Windows.Media.Animation.DoubleAnimation(0.30, 0.95, TimeSpan.FromMilliseconds(1800))
                    {
                        AutoReverse = true,
                        RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
                    };
                    System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(shadowPulse, gpuFps);
                    IslandGlowShadow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, shadowPulse);
                }
            }
        }
        else
        {
            IslandGlowHalo.BeginAnimation(OpacityProperty, null);
            if (hasGlowShadow) IslandGlowShadow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, null);
            islandGlowAnimating = false;
            IslandGlowHalo.Opacity = 0.85;
            if (hasGlowShadow) IslandGlowShadow.Opacity = 0.65;
        }
    }

    private void BuildIslandDrawerBody()
    {
        IslandDrawerBody.Children.Clear();

        // Tier 1: Monthly usage + budget pacing
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var leftHeader = new StackPanel();
        var caption = new TextBlock { Text = UiText.T("本月内部用量", "MONTH TO DATE"), FontSize = 9.5 };
        caption.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
        var amount = new TextBlock
        {
            Text = data == null ? UiText.T("未同步", "—") : Money(data.Total),
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 1, 0, 0)
        };
        amount.SetResourceReference(TextBlock.ForegroundProperty, "SkinText");
        leftHeader.Children.Add(caption);
        leftHeader.Children.Add(amount);
        header.Children.Add(leftHeader);

        string? badgeText = miniTodayDelta.HasValue
            ? FormatIslandDelta("今日 ", "Today ", miniTodayDelta)
            : recentBurnRatePerHour.HasValue
                ? (preferences.HideAmounts ? "••••/h" : $"${recentBurnRatePerHour.Value:0.00}/h")
                : (!string.IsNullOrWhiteSpace(MonthLabel.Text) ? MonthLabel.Text : null);
        var rightHeader = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        if (!string.IsNullOrEmpty(badgeText))
        {
            var badge = new Border
            {
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            badge.SetResourceReference(Border.BackgroundProperty, "SkinPanel");
            badge.SetResourceReference(Border.BorderBrushProperty, "SkinEdge");
            var badgeLabel = new TextBlock { Text = badgeText, FontSize = 9.5, FontWeight = FontWeights.SemiBold };
            badgeLabel.SetResourceReference(TextBlock.ForegroundProperty, "SkinAccent");
            badge.Child = badgeLabel;
            rightHeader.Children.Add(badge);
        }
        var pinInner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        pinInner.Children.Add(new System.Windows.Shapes.Path
        {
            Width = 11,
            Height = 11,
            Stretch = Stretch.Uniform,
            StrokeThickness = 1.5,
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Stroke = Brush(Topmost ? SkinTheme.Current.Accent : SkinTheme.Current.Muted),
            Data = Geometry.Parse(Topmost ? PinnedIconData : UnpinnedIconData)
        });
        var pinLabel = new TextBlock
        {
            Text = Topmost ? UiText.T("已置顶", "Pinned") : UiText.T("未置顶", "Unpinned"),
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (Topmost) pinLabel.SetResourceReference(TextBlock.ForegroundProperty, "SkinAccent");
        else pinLabel.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
        pinInner.Children.Add(pinLabel);

        var pinBtn = new Button
        {
            Height = 22,
            Padding = new Thickness(7, 0, 7, 0),
            Cursor = Cursors.Hand,
            Style = (Style)FindResource("GlassButtonStyle"),
            ToolTip = Topmost
                ? UiText.T("当前已置顶 · 点击取消置顶", "Pinned on top · click to unpin")
                : UiText.T("当前未置顶 · 点击置顶到最上层", "Not pinned · click to pin on top"),
            Content = pinInner
        };
        if (Topmost) pinBtn.BorderBrush = Brush(SkinTheme.Current.Accent);
        pinBtn.Click += (_, _) => { TogglePin(this, new RoutedEventArgs()); ReinforceTopmost(); BuildIslandDrawerBody(); };
        rightHeader.Children.Add(pinBtn);
        Grid.SetColumn(rightHeader, 1);
        header.Children.Add(rightHeader);
        IslandDrawerBody.Children.Add(header);

        var pacing = data?.Ok == true ? QuotaForecasting.PacingWithDefault(data, preferences, DateTimeOffset.UtcNow) : null;
        if (pacing != null)
        {
            var track = new Grid { Height = 4, Background = Brush("#253349"), ClipToBounds = true, Margin = new Thickness(0, 6, 0, 4) };
            double used = Math.Clamp((double)pacing.UsedRatio, 0, 1);
            if (used > 0)
            {
                var fillGrid = new Grid();
                fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(used, GridUnitType.Star) });
                fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, 1.0 - used), GridUnitType.Star) });
                var fill = new Border { CornerRadius = new CornerRadius(2) };
                if (pacing.UsedRatio >= 1m) fill.Background = Brush("#F09380");
                else if (pacing.UsedRatio >= 0.8m) fill.Background = Brush("#E1B663");
                else fill.SetResourceReference(Border.BackgroundProperty, "SkinAccent");
                fillGrid.Children.Add(fill);
                track.Children.Add(fillGrid);
            }
            double elapsed = Math.Clamp((double)pacing.ElapsedRatio, 0, 1);
            var markerGrid = new Grid();
            markerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(elapsed, GridUnitType.Star) });
            markerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, 1.0 - elapsed), GridUnitType.Star) });
            var marker = new Border { Width = 2, HorizontalAlignment = HorizontalAlignment.Right, Background = Brush("#E8F1FF"), Opacity = 0.85 };
            markerGrid.Children.Add(marker);
            track.Children.Add(markerGrid);
            IslandDrawerBody.Children.Add(track);

            string budgetTitle = pacing.IsDefaultBudget ? UiText.T("参考阈值", "Ref") : UiText.T("阈值", "of");
            var pacingLabel = new TextBlock
            {
                Text = UiText.T(
                    $"已达 {pacing.UsedRatio * 100:0.#}% · {budgetTitle} {Money(pacing.Budget)} · 剩余日均 {Money(pacing.DailyAllowanceRemaining)}",
                    $"{pacing.UsedRatio * 100:0.#}% {budgetTitle} {Money(pacing.Budget)} · {Money(pacing.DailyAllowanceRemaining)}/day left"),
                FontSize = 9.5,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            pacingLabel.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
            IslandDrawerBody.Children.Add(pacingLabel);
        }
        else if (data != null)
        {
            var subtitle = new TextBlock
            {
                Text = UiText.T($"{data.Accounts.Count} 个企业账户", $"{data.Accounts.Count} enterprise accounts") +
                       (string.IsNullOrWhiteSpace(MonthLabel.Text) ? "" : $" · {MonthLabel.Text}"),
                FontSize = 9.5,
                Margin = new Thickness(0, 3, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            subtitle.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
            IslandDrawerBody.Children.Add(subtitle);
        }

        // Tier 2: Mini growth sparkline card
        var sparkCard = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 8, 0, 0),
            Cursor = Cursors.Hand,
            ToolTip = UiText.T("点击打开用量历史趋势", "Click to open usage history")
        };
        sparkCard.SetResourceReference(Border.BackgroundProperty, "SkinPanel");
        sparkCard.SetResourceReference(Border.BorderBrushProperty, "SkinEdge");
        sparkCard.MouseLeftButtonUp += (_, e) => { e.Handled = true; SetIslandDrawerOpen(false); OpenHistory(this, new RoutedEventArgs()); };

        var sparkGrid = new Grid();
        sparkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sparkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132) });

        var sparkText = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        var sparkTitle = new TextBlock { Text = UiText.T("增长曲线 ↗", "Growth ↗"), FontSize = 10, FontWeight = FontWeights.SemiBold };
        sparkTitle.SetResourceReference(TextBlock.ForegroundProperty, "SkinAccent");
        var sparkNet = new TextBlock
        {
            Text = string.IsNullOrEmpty(islandHistoryNetText)
                ? UiText.T($"{HistoryRanges.Label(preferences.HistoryRange)}净增长 —", $"{HistoryRanges.Label(preferences.HistoryRange)} net —")
                : islandHistoryNetText,
            FontSize = 9.5,
            Margin = new Thickness(0, 3, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        sparkNet.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
        sparkText.Children.Add(sparkTitle);
        sparkText.Children.Add(sparkNet);
        sparkGrid.Children.Add(sparkText);

        var spark = new HistoryChart { Mini = true, Height = 34, IsHitTestVisible = false };
        spark.SetData(islandHistoryPoints, from: islandHistoryFrom, until: islandHistoryUntil);
        Grid.SetColumn(spark, 1);
        sparkGrid.Children.Add(spark);
        sparkCard.Child = sparkGrid;
        IslandDrawerBody.Children.Add(sparkCard);

        // Tier 3: Model breakdown
        var summary = ModelSpendAnalytics.Summarize(data);
        if (summary != null)
        {
            var modelGrid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            modelGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            modelGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var donut = new ModelDonutChart { Width = 86, Height = 86, Margin = new Thickness(0, 0, 12, 0), Cursor = Cursors.Hand };
            donut.SetData(summary, preferences.HideAmounts);
            donut.Clicked += () => { SetIslandDrawerOpen(false); OpenInsights(4); };
            modelGrid.Children.Add(donut);

            var list = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, Background = Brushes.Transparent };
            list.MouseLeftButtonUp += (_, e) => { e.Handled = true; SetIslandDrawerOpen(false); OpenInsights(4); };
            Grid.SetColumn(list, 1);
            int limit = Math.Min(4, summary.Items.Count);
            for (int i = 0; i < limit; i++)
            {
                var item = summary.Items[i];
                var row = new Grid { Margin = new Thickness(0, 0, 0, i == limit - 1 ? 0 : 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var dot = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = Brush(item.ColorHex), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
                var name = new TextBlock { Text = item.Name, FontSize = 10.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
                name.SetResourceReference(TextBlock.ForegroundProperty, "SkinText");
                Grid.SetColumn(name, 1);
                var share = new TextBlock { Text = $"{item.SharePercent:0.0}%", FontSize = 9.5, Margin = new Thickness(6, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                share.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
                Grid.SetColumn(share, 2);
                var cost = new TextBlock { Text = Money(item.Cost), FontSize = 10.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
                cost.SetResourceReference(TextBlock.ForegroundProperty, "SkinText");
                Grid.SetColumn(cost, 3);
                row.Children.Add(dot); row.Children.Add(name); row.Children.Add(share); row.Children.Add(cost);
                list.Children.Add(row);
            }
            modelGrid.Children.Add(list);
            IslandDrawerBody.Children.Add(modelGrid);
        }
        else
        {
            var info = new TextBlock
            {
                Text = UiText.T("暂无模型分布数据（T-1 更新）", "Model breakdown unavailable yet (T-1)"),
                FontSize = 10,
                Margin = new Thickness(0, 8, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            info.SetResourceReference(TextBlock.ForegroundProperty, "SkinMuted");
            IslandDrawerBody.Children.Add(info);
        }

        var actions = new UniformGrid { Columns = 4, Margin = new Thickness(0, 10, 0, 0) };
        Button QuickBtn(string text, Action click)
        {
            var b = new Button
            {
                Content = text,
                Style = (Style)FindResource("GlassButtonStyle"),
                FontSize = 9.5,
                Padding = new Thickness(4, 4, 4, 4),
                Margin = new Thickness(2, 0, 2, 0)
            };
            b.Click += (_, _) => click();
            return b;
        }
        actions.Children.Add(QuickBtn(UiText.T("展开面板", "Expand"), () => SetDisplayMode(preferences.MiniReturnMode == "compact" ? "compact" : "full")));
        actions.Children.Add(QuickBtn(HasActiveMeasurement ? UiText.T("结束计量", "End task") : UiText.T("开始计量", "Start task"), () => ToggleRecordPoint(this, new RoutedEventArgs())));
        actions.Children.Add(QuickBtn(UiText.T("迷你模式", "Mini"), () => SetDisplayMode("mini")));
        actions.Children.Add(QuickBtn(UiText.T("换肤", "Skins"), () => { SetIslandDrawerOpen(false); OpenSkins(this, new RoutedEventArgs()); }));
        IslandDrawerBody.Children.Add(actions);
    }

    private void ApplyIslandPreset(string primary, string slot2, string slot3)
    {
        preferences.IslandPrimaryMetric = primary;
        preferences.IslandSlot2 = slot2;
        preferences.IslandSlot3 = slot3;
        RefreshIslandView();
        SavePreferences();
        _ = RefreshMiniHistoryAsync();
    }

    private static string IslandOptionLabel(string key) => key switch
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

    private ContextMenu BuildIslandContextMenu()
    {
        var menu = new ContextMenu();
        MenuItem ActionItem(ItemCollection items, string zh, string en, Action action)
        {
            var item = new MenuItem { Header = UiText.T(zh, en) };
            item.Click += (_, _) => action();
            items.Add(item);
            return item;
        }

        ActionItem(menu.Items, "展开主面板", "Expand main panel", () => SetDisplayMode(preferences.MiniReturnMode == "compact" ? "compact" : "full"));
        ActionItem(menu.Items, "切换至迷你数字模式", "Switch to mini mode", () => SetDisplayMode("mini"));
        ActionItem(menu.Items, "顶部居中归位", "Reset to top center", () => { PositionIslandAtTop(forceCenter: true); SavePreferences(); });
        menu.Items.Add(new Separator());

        var display = new MenuItem { Header = UiText.T("灵动岛显示", "Island display") };
        void AddPreset(string zh, string en, string p, string s2, string s3)
        {
            var item = ActionItem(display.Items, zh, en, () => ApplyIslandPreset(p, s2, s3));
            item.IsCheckable = true;
            item.IsChecked = preferences.IslandPrimaryMetric == p && preferences.IslandSlot2 == s2 && preferences.IslandSlot3 == s3;
        }
        AddPreset("极简（仅金额）", "Minimal (amount only)", "total", "none", "none");
        AddPreset("窄版（金额 · 今日）", "Compact (amount · today)", "total", "today", "none");
        AddPreset("窄版（金额 · 模型）", "Compact (amount · model)", "total", "model", "none");
        AddPreset("默认（金额 · 今日 · 模型）", "Default (amount · today · model)", "total", "today", "model");
        AddPreset("专注（金额 · 任务 · 速率）", "Focus (amount · task · rate)", "total", "task", "rate");
        display.Items.Add(new Separator());

        void AddSlotMenu(string zh, string en, string currentKey, string[] keys, Action<string> select)
        {
            var sub = new MenuItem { Header = $"{UiText.T(zh, en)}：{IslandOptionLabel(currentKey)}" };
            foreach (string key in keys)
            {
                var opt = new MenuItem
                {
                    Header = IslandOptionLabel(key),
                    IsCheckable = true,
                    IsChecked = currentKey == key,
                    IsEnabled = key != "task" || HasActiveMeasurement
                };
                opt.Click += (_, _) => { select(key); RefreshIslandView(); SavePreferences(); _ = RefreshMiniHistoryAsync(); };
                sub.Items.Add(opt);
            }
            display.Items.Add(sub);
        }
        AddSlotMenu("主数字", "Primary", preferences.IslandPrimaryMetric, new[] { "total", "today", "7d", "task" }, k => preferences.IslandPrimaryMetric = k);
        AddSlotMenu("第二项", "Slot 2", preferences.IslandSlot2, new[] { "model", "today", "7d", "budget", "rate", "task", "none" }, k => preferences.IslandSlot2 = k);
        AddSlotMenu("第三项", "Slot 3", preferences.IslandSlot3, new[] { "auto", "rate", "today", "budget", "model", "task", "none" }, k => preferences.IslandSlot3 = k);
        display.Items.Add(new Separator());

        var clickExpand = ActionItem(display.Items, "单击胶囊展开抽屉", "Click pill to expand drawer", () =>
        {
            preferences.IslandClickToExpand = !preferences.IslandClickToExpand;
            SavePreferences();
        });
        clickExpand.IsCheckable = true;
        clickExpand.IsChecked = preferences.IslandClickToExpand;

        string hoverSummary = !preferences.IslandAutoExpandOnHover
            ? UiText.T("关闭（仅单击）", "Off (click only)")
            : UiText.T($"停留 {preferences.IslandHoverDelayMs / 1000.0:0.#} 秒", $"{preferences.IslandHoverDelayMs / 1000.0:0.#}s delay");
        var hoverMenu = new MenuItem { Header = $"{UiText.T("悬停展开抽屉", "Hover to expand")}：{hoverSummary}" };
        var hoverOff = ActionItem(hoverMenu.Items, "关闭（仅单击展开）", "Off (click only)", () =>
        {
            preferences.IslandAutoExpandOnHover = false;
            SavePreferences();
        });
        hoverOff.IsCheckable = true;
        hoverOff.IsChecked = !preferences.IslandAutoExpandOnHover;
        hoverMenu.Items.Add(new Separator());
        foreach (int ms in SettingsPolicy.IslandHoverDelayOptions)
        {
            string sec = $"{ms / 1000.0:0.#}";
            string zh = ms == 2000 ? $"停留 {sec} 秒（默认）" : $"停留 {sec} 秒";
            string en = ms == 2000 ? $"{sec}s delay (default)" : $"{sec}s delay";
            var opt = ActionItem(hoverMenu.Items, zh, en, () =>
            {
                preferences.IslandAutoExpandOnHover = true;
                preferences.IslandHoverDelayMs = ms;
                SavePreferences();
            });
            opt.IsCheckable = true;
            opt.IsChecked = preferences.IslandAutoExpandOnHover && preferences.IslandHoverDelayMs == ms;
        }
        display.Items.Add(hoverMenu);

        var glowRing = ActionItem(display.Items, "灵动岛光圈（同步阈值进度）", "Island glow ring (budget progress)", () =>
        {
            preferences.IslandGlowRing = !preferences.IslandGlowRing;
            RefreshIslandGlowRing();
            SavePreferences();
        });
        glowRing.IsCheckable = true;
        glowRing.IsChecked = preferences.IslandGlowRing;

        var motionToggle = ActionItem(display.Items, "动态效果（光圈流光 / 动画）", "Motion effects (glow / shimmer)", () =>
        {
            preferences.ReduceMotion = !preferences.ReduceMotion;
            RefreshDisplayEffects();
            RefreshPacingBar();
            RefreshIslandGlowRing();
            SavePreferences();
        });
        motionToggle.IsCheckable = true;
        motionToggle.IsChecked = !preferences.ReduceMotion;

        var pinTop = ActionItem(display.Items, "始终置顶（最上层）", "Always on top", () =>
        {
            TogglePin(this, new RoutedEventArgs());
            ReinforceTopmost();
        });
        pinTop.IsCheckable = true;
        pinTop.IsChecked = Topmost;
        menu.Items.Add(display);

        menu.Items.Add(new Separator());
        ActionItem(menu.Items, HasActiveMeasurement ? "结束并保存计量" : "开始任务计量…", HasActiveMeasurement ? "End & save measurement" : "Start task measurement…", () => ToggleRecordPoint(this, new RoutedEventArgs()));
        if (HasActiveMeasurement)
            ActionItem(menu.Items, "添加阶段标记…", "Add stage marker…", AddTaskMarker);
        ActionItem(menu.Items, "本月 AI 战报…", "Monthly AI Digest…", () => OpenInsights(5));
        ActionItem(menu.Items, "换肤与背景…", "Skins & background…", () => OpenSkins(this, new RoutedEventArgs()));
        ActionItem(menu.Items, "设置…", "Settings…", OpenPreferences);
        string updateZh = availableUpdate != null ? $"发现新版本 v{availableUpdate.Version}…" : "检查更新…";
        string updateEn = availableUpdate != null ? $"Update available v{availableUpdate.Version}…" : "Check for updates…";
        ActionItem(menu.Items, updateZh, updateEn, OpenUpdates);
        menu.Items.Add(new Separator());
        ActionItem(menu.Items, "退出 Copilot Pulse", "Exit Copilot Pulse", Close);
        UiText.Apply(menu);
        return menu;
    }

    private void IslandEnter(object sender, MouseEventArgs e)
    {
        EnsureIslandTimers();
        islandCloseTimer.Stop();
        if (preferences.IslandAutoExpandOnHover && IslandDrawer.Visibility != Visibility.Visible)
        {
            islandOpenTimer.Interval = TimeSpan.FromMilliseconds(preferences.IslandHoverDelayMs);
            islandOpenTimer.Stop();
            islandOpenTimer.Start();
        }
    }

    private void IslandLeave(object sender, MouseEventArgs e)
    {
        EnsureIslandTimers();
        islandOpenTimer.Stop();
        islandPointerDown = false;
        if (IslandDrawer.Visibility == Visibility.Visible)
            islandCloseTimer.Start();
    }

    private void IslandMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            islandPointerDown = false;
            islandDragged = false;
            islandOpenTimer.Stop();
            SetDisplayMode(preferences.MiniReturnMode == "compact" ? "compact" : "full");
            e.Handled = true;
            return;
        }
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            islandPointerDown = true;
            islandDragged = false;
            islandDownScreen = PointToScreen(e.GetPosition(this));
            e.Handled = true;
        }
    }

    private void IslandMouseMove(object sender, MouseEventArgs e)
    {
        if (!islandPointerDown || e.LeftButton != MouseButtonState.Pressed || preferences.DesktopLocked) return;
        Point cur = PointToScreen(e.GetPosition(this));
        if (Math.Abs(cur.X - islandDownScreen.X) < 4 && Math.Abs(cur.Y - islandDownScreen.Y) < 4) return;
        islandPointerDown = false;
        islandDragged = true;
        islandOpenTimer.Stop();
        if (IslandDrawer.Visibility == Visibility.Visible) SetIslandDrawerOpen(false);
        BeginDesktopDrag();
        try { DragMove(); }
        finally { EndDesktopDrag(); if (!App.Demo && !App.Smoke) { preferences.IslandLeft = Left; preferences.IslandTop = Top; SavePreferences(); } }
    }

    private void IslandMouseUp(object sender, MouseButtonEventArgs e)
    {
        bool clicked = islandPointerDown && !islandDragged;
        islandPointerDown = false;
        islandDragged = false;
        if (!clicked) return;
        if (preferences.IslandClickToExpand || preferences.DesktopLocked)
        {
            EnsureIslandTimers();
            islandOpenTimer.Stop();
            islandCloseTimer.Stop();
            SetIslandDrawerOpen(IslandDrawer.Visibility != Visibility.Visible);
            e.Handled = true;
        }
    }

    private void IslandContextMenu(object sender, MouseButtonEventArgs e)
    {
        var menu = BuildIslandContextMenu();
        menu.PlacementTarget = IslandPill;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
        e.Handled = true;
    }
}

internal sealed class IslandHaloRing : FrameworkElement
{
    private double progressRatio;
    private Color accent = Color.FromRgb(120, 239, 176);
    private Color secondary = Color.FromRgb(166, 213, 192);
    private Color edge = Color.FromRgb(52, 88, 74);
    private readonly RotateTransform shimmerRotate = new(0, 0.5, 0.5);
    private LinearGradientBrush? shimmerBrush;
    private bool motionActive;

    public void SetState(double ratio, Color accentColor, Color secondaryColor, Color edgeColor)
    {
        progressRatio = Math.Clamp(ratio, 0.0, 1.0);
        if (shimmerBrush == null || accent != accentColor || secondary != secondaryColor)
        {
            shimmerBrush = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5), RelativeTransform = shimmerRotate };
            shimmerBrush.GradientStops.Add(new GradientStop(secondaryColor, 0.0));
            shimmerBrush.GradientStops.Add(new GradientStop(accentColor, 0.36));
            shimmerBrush.GradientStops.Add(new GradientStop(Colors.White, 0.50));
            shimmerBrush.GradientStops.Add(new GradientStop(accentColor, 0.64));
            shimmerBrush.GradientStops.Add(new GradientStop(secondaryColor, 1.0));
        }
        accent = accentColor;
        secondary = secondaryColor;
        edge = edgeColor;
        InvalidateVisual();
    }

    public void SetMotion(bool animate, int fps)
    {
        if (animate == motionActive) return;
        motionActive = animate;
        if (animate)
        {
            var rot = new System.Windows.Media.Animation.DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(2400))
            {
                RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
            };
            System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(rot, fps);
            shimmerRotate.BeginAnimation(RotateTransform.AngleProperty, rot);
        }
        else
        {
            shimmerRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            shimmerRotate.Angle = 0;
        }
    }

    private static Point PointAtDistance(double dist, double x0, double y0, double x1, double y1, double r, double straight)
    {
        double cx = (x0 + x1) / 2.0;
        double halfTop = straight / 2.0;
        double arcLen = Math.PI * r;
        if (dist <= halfTop) return new Point(cx + dist, y0);
        dist -= halfTop;
        if (dist <= arcLen)
        {
            double a = -Math.PI / 2.0 + (dist / r);
            return new Point((x1 - r) + r * Math.Cos(a), (y0 + r) + r * Math.Sin(a));
        }
        dist -= arcLen;
        if (dist <= straight) return new Point((x1 - r) - dist, y1);
        dist -= straight;
        if (dist <= arcLen)
        {
            double a = Math.PI / 2.0 + (dist / r);
            return new Point((x0 + r) + r * Math.Cos(a), (y0 + r) + r * Math.Sin(a));
        }
        dist -= arcLen;
        return new Point((x0 + r) + Math.Min(halfTop, dist), y0);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 8 || h < 8) return;
        const double stroke = 2.2;
        double pad = stroke / 2.0;
        double x0 = pad, y0 = pad, x1 = w - pad, y1 = h - pad;
        double rw = x1 - x0, rh = y1 - y0;
        if (rw <= 0 || rh <= 0) return;

        double r = Math.Min(rh / 2.0, rw / 2.0);
        double cx = (x0 + x1) / 2.0;

        // Closed stadium path starting at 12 o'clock (cx, y0) going clockwise
        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(new Point(cx, y0), isFilled: false, isClosed: true);
            ctx.LineTo(new Point(x1 - r, y0), isStroked: true, isSmoothJoin: true);
            ctx.ArcTo(new Point(x1 - r, y1), new Size(r, r), 0, isLargeArc: false, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: true);
            ctx.LineTo(new Point(x0 + r, y1), isStroked: true, isSmoothJoin: true);
            ctx.ArcTo(new Point(x0 + r, y0), new Size(r, r), 0, isLargeArc: false, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: true);
            ctx.LineTo(new Point(cx, y0), isStroked: true, isSmoothJoin: true);
        }
        geom.Freeze();

        var trackBrush = new SolidColorBrush(Color.FromArgb(72, edge.R, edge.G, edge.B));
        trackBrush.Freeze();
        var trackPen = new Pen(trackBrush, stroke);
        trackPen.Freeze();
        dc.DrawGeometry(null, trackPen, geom);

        double straight = Math.Max(0, rw - 2.0 * r);
        double perimeter = 2.0 * straight + 2.0 * Math.PI * r;
        double filled = progressRatio * perimeter;
        if (filled <= 0.5) return;

        Brush activeBrush = shimmerBrush ?? (Brush)new LinearGradientBrush(accent, secondary, new Point(0.5, 0.0), new Point(0.5, 1.0));
        var dashPen = new Pen(activeBrush, stroke)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            DashCap = PenLineCap.Round
        };
        if (progressRatio < 0.999)
            dashPen.DashStyle = new DashStyle(new[] { filled / stroke, (perimeter + 20.0) / stroke }, 0);
        dc.DrawGeometry(null, dashPen, geom);

        if (progressRatio is > 0.01 and < 0.995)
        {
            var tip = PointAtDistance(filled, x0, y0, x1, y1, r, straight);
            var tipHalo = new SolidColorBrush(Color.FromArgb(95, accent.R, accent.G, accent.B));
            tipHalo.Freeze();
            var tipCore = new SolidColorBrush(Color.FromRgb(
                (byte)Math.Min(255, accent.R + 75),
                (byte)Math.Min(255, accent.G + 75),
                (byte)Math.Min(255, accent.B + 75)));
            tipCore.Freeze();
            dc.DrawEllipse(tipHalo, null, tip, 4.2, 4.2);
            dc.DrawEllipse(tipCore, null, tip, 1.9, 1.9);
        }
    }
}
