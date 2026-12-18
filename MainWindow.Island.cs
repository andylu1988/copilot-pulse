using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace CopilotPulse;

public partial class MainWindow
{
    private readonly DispatcherTimer islandOpenTimer = new() { Interval = TimeSpan.FromMilliseconds(180) };
    private readonly DispatcherTimer islandCloseTimer = new() { Interval = TimeSpan.FromMilliseconds(260) };
    private bool islandTimersWired;

    private void EnsureIslandTimers()
    {
        if (islandTimersWired) return;
        islandTimersWired = true;
        islandOpenTimer.Tick += (_, _) => { islandOpenTimer.Stop(); SetIslandDrawerOpen(true); };
        islandCloseTimer.Tick += (_, _) => { islandCloseTimer.Stop(); SetIslandDrawerOpen(false); };
    }

    private void PositionIslandAtTop()
    {
        if (!IsLoaded) return;
        try
        {
            var area = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea;
            var dpi = VisualTreeHelper.GetDpi(this);
            double widthDip = Width;
            automaticMove = true;
            Left = area.Left / dpi.DpiScaleX + (area.Width / dpi.DpiScaleX - widthDip) / 2.0;
            Top = area.Top / dpi.DpiScaleY + 6;
            automaticMove = false;
            untuckedLeft = Left;
            if (!App.Demo && !App.Smoke) { preferences.Left = Left; preferences.Top = Top; }
        }
        catch (InvalidOperationException) { }
    }

    private void SetIslandDrawerOpen(bool open)
    {
        if (preferences.DisplayMode != "island") return;
        if (open)
        {
            BuildIslandDrawerBody();
            IslandDrawer.Visibility = Visibility.Visible;
        }
        else
        {
            IslandDrawer.Visibility = Visibility.Collapsed;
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
        IslandAmount.Text = data == null ? UiText.T("未同步", "—") : Money(data.Total);

        var topModel = ModelSpendAnalytics.Summarize(data)?.TopModel;
        if (topModel != null)
        {
            IslandModel.Text = $"{topModel.Name} {topModel.SharePercent:0}%";
            IslandModel.Visibility = Visibility.Visible;
            IslandModelSep.Visibility = Visibility.Visible;
        }
        else
        {
            IslandModel.Visibility = Visibility.Collapsed;
            IslandModelSep.Visibility = Visibility.Collapsed;
        }

        string? rateText = null;
        if (!preferences.HideAmounts)
        {
            if (recentBurnRatePerHour.HasValue && recentBurnRatePerHour.Value > 0)
                rateText = $"${recentBurnRatePerHour.Value:0.00}/h";
            else if (miniTodayDelta.HasValue)
                rateText = UiText.T("今 ", "Today ") + HistoryChart.Signed(miniTodayDelta.Value);
        }
        if (!string.IsNullOrEmpty(rateText))
        {
            IslandRate.Text = rateText;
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
    }

    private void BuildIslandDrawerBody()
    {
        IslandDrawerBody.Children.Clear();
        var summary = ModelSpendAnalytics.Summarize(data);
        if (summary != null)
        {
            var topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var donut = new ModelDonutChart { Width = 86, Height = 86, Margin = new Thickness(0, 0, 12, 0), Cursor = Cursors.Hand };
            donut.SetData(summary, preferences.HideAmounts);
            donut.Clicked += () => { SetIslandDrawerOpen(false); OpenInsights(4); };
            topGrid.Children.Add(donut);

            var list = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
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
            topGrid.Children.Add(list);
            IslandDrawerBody.Children.Add(topGrid);
        }
        else
        {
            var info = new TextBlock
            {
                Text = data == null ? UiText.T("尚未同步用量数据", "No usage reading yet") : UiText.T($"本月累计 {Money(data.Total)} · {data.Accounts.Count} 个企业账户", $"MTD {Money(data.Total)} · {data.Accounts.Count} enterprise accounts"),
                FontSize = 11,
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
        actions.Children.Add(QuickBtn(UiText.T("AI 战报", "Digest"), () => { SetIslandDrawerOpen(false); OpenInsights(5); }));
        actions.Children.Add(QuickBtn(UiText.T("换肤", "Skins"), () => { SetIslandDrawerOpen(false); OpenSkins(this, new RoutedEventArgs()); }));
        IslandDrawerBody.Children.Add(actions);
    }

    private void IslandEnter(object sender, MouseEventArgs e)
    {
        EnsureIslandTimers();
        islandCloseTimer.Stop();
        if (preferences.IslandAutoExpandOnHover && IslandDrawer.Visibility != Visibility.Visible)
            islandOpenTimer.Start();
    }

    private void IslandLeave(object sender, MouseEventArgs e)
    {
        EnsureIslandTimers();
        islandOpenTimer.Stop();
        if (IslandDrawer.Visibility == Visibility.Visible)
            islandCloseTimer.Start();
    }

    private void IslandMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            SetDisplayMode(preferences.MiniReturnMode == "compact" ? "compact" : "full");
            e.Handled = true;
            return;
        }
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            if (preferences.DesktopLocked)
            {
                SetIslandDrawerOpen(IslandDrawer.Visibility != Visibility.Visible);
                e.Handled = true;
                return;
            }
            BeginDesktopDrag();
            try { e.Handled = true; DragMove(); }
            finally { EndDesktopDrag(); }
        }
    }

    private void IslandContextMenu(object sender, MouseButtonEventArgs e)
    {
        var menu = BuildSettingsMenu();
        menu.PlacementTarget = IslandPill;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
        e.Handled = true;
    }
}
