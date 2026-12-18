using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace CopilotPulse;

public partial class MainWindow
{
    private void SelectMiniMetric(string metric, bool enterMini)
    {
        if (metric == "task" && !HasActiveMeasurement) return;
        preferences.MiniShowRecordDelta = metric == "task";
        preferences.MiniHistoryRange = metric is "task" or "total" ? "" : HistoryRanges.Normalize(metric);
        miniTrendDelta = null;
        RefreshMiniRecordDeltaButton(); RefreshUsageProgress();
        if (enterMini) SetDisplayMode("mini");
        SavePreferences(); _ = RefreshMiniHistoryAsync();
    }

    private string CurrentPrimaryMetricLabel() =>
        ShowMiniTaskDelta ? UiText.T("任务增量", "Task delta")
        : ShowMiniHistoryDelta ? UiText.Range(preferences.MiniHistoryRange) + UiText.T("增量", " delta")
        : UiText.T("本月累计", "Monthly total");

    private string CurrentSecondaryMetricLabel()
    {
        if (!preferences.MiniDualMetrics) return UiText.T("已关闭", "Off");
        string key = preferences.MiniSecondaryMetric;
        return key == "auto" ? UiText.T("自动搭配", "Auto")
            : key == "total" ? UiText.T("本月累计", "Monthly total")
            : key == "task" ? UiText.T("任务增量", "Task delta")
            : key == "rate" ? UiText.T("消耗速率 ($/h)", "Burn rate ($/h)")
            : key == "model" ? UiText.T("主力模型", "Top model")
            : UiText.Range(key) + UiText.T("增量", " delta");
    }

    private IEnumerable<object> MiniMetricItems(bool enterMini)
    {
        RefreshMiniRecordDeltaButton();
        MenuItem Metric(string key, string label, bool enabled = true)
        {
            var item = new MenuItem
            {
                Header = label,
                Tag = key,
                IsCheckable = true,
                IsEnabled = enabled,
                IsChecked = key == "task" ? ShowMiniTaskDelta : key == "total" ? !ShowMiniTaskDelta && !ShowMiniHistoryDelta : ShowMiniHistoryDelta && preferences.MiniHistoryRange == key
            };
            item.Click += (_, _) => SelectMiniMetric(key, enterMini);
            if (!enabled)
            {
                item.ToolTip = UiText.T("请先开始任务计量。结束后自动恢复本月累计。", "Start a task first. Returns to monthly total when the task ends.");
                ToolTipService.SetShowOnDisabled(item, true);
            }
            return item;
        }

        if (enterMini)
        {
            var goMini = new MenuItem { Header = UiText.T("进入迷你数字模式", "Enter mini mode"), Tag = "enter-mini" };
            goMini.Click += (_, _) => SetDisplayMode("mini");
            yield return goMini;
        }
        var goIsland = new MenuItem { Header = UiText.T("切换至灵动岛（顶边胶囊）", "Switch to Dynamic Island"), Tag = "enter-island" };
        goIsland.Click += (_, _) => SetDisplayMode("island");
        yield return goIsland;
        if (!enterMini)
        {
            var expand = new MenuItem { Header = UiText.T("展开主面板", "Expand main panel"), Tag = "expand-main" };
            expand.Click += (_, _) => ExpandMini(this, new RoutedEventArgs());
            yield return expand;
        }
        yield return new Separator();

        var primary = new MenuItem
        {
            Header = UiText.T($"主数字：{CurrentPrimaryMetricLabel()}", $"Primary: {CurrentPrimaryMetricLabel()}"),
            Tag = "primary"
        };
        primary.Items.Add(Metric("total", UiText.T("本月累计（总用量）", "Monthly total")));
        primary.Items.Add(Metric("task", UiText.T("任务增量", "Task delta"), HasActiveMeasurement));
        primary.Items.Add(new Separator());
        foreach (string range in new[] { "today", "24h", "7d", "month" })
            primary.Items.Add(Metric(range, UiText.Range(range) + UiText.T("增量", " delta")));
        string[] months;
        try { months = demoHistory?.Select(f => f.Period).Distinct().OrderByDescending(m => m).ToArray() ?? history?.AvailableMonths() ?? Array.Empty<string>(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { months = Array.Empty<string>(); }
        if (months.Length > 0)
        {
            var archive = new MenuItem { Header = UiText.T("历史月份增量", "Historical month delta") };
            foreach (string month in months) archive.Items.Add(Metric(month, month));
            primary.Items.Add(archive);
        }
        yield return primary;

        var secondary = new MenuItem
        {
            Header = UiText.T($"副指标：{CurrentSecondaryMetricLabel()}", $"Secondary: {CurrentSecondaryMetricLabel()}"),
            Tag = "secondary"
        };
        var dual = new MenuItem
        {
            Header = UiText.T("显示底部副指标", "Show bottom secondary metric"),
            Tag = "dual",
            IsCheckable = true,
            IsChecked = preferences.MiniDualMetrics,
            ToolTip = UiText.T("关闭后迷你模式仅显示主数字。", "Hide the secondary line below the main number.")
        };
        dual.Click += (_, _) => { preferences.MiniDualMetrics = dual.IsChecked; RefreshUsageProgress(); SavePreferences(); };
        secondary.Items.Add(dual);
        secondary.Items.Add(new Separator());
        foreach (var key in new[] { "auto", "today", "24h", "7d", "month", "rate", "model", "total", "task" })
        {
            string label = key == "auto" ? UiText.T("自动搭配", "Automatic pairing")
                : key == "total" ? UiText.T("本月累计", "Monthly total")
                : key == "task" ? UiText.T("任务增量", "Task delta")
                : key == "rate" ? UiText.T("消耗速率 ($/h)", "Burn rate ($/h)")
                : key == "model" ? UiText.T("主力模型", "Top model")
                : UiText.Range(key) + UiText.T("增量", " delta");
            var item = new MenuItem
            {
                Header = label,
                Tag = key,
                IsCheckable = true,
                IsChecked = preferences.MiniDualMetrics && preferences.MiniSecondaryMetric == key,
                IsEnabled = key != "task" || HasActiveMeasurement
            };
            item.Click += (_, _) => SelectMiniSecondaryMetric(key);
            secondary.Items.Add(item);
        }
        yield return secondary;

        yield return new Separator();
        var taskToggle = new MenuItem
        {
            Header = HasActiveMeasurement ? UiText.T("结束并保存计量", "End & save measurement") : UiText.T("开始任务计量…", "Start task measurement…"),
            Tag = "task-toggle"
        };
        taskToggle.Click += (_, _) => ToggleRecordPoint(this, new RoutedEventArgs());
        yield return taskToggle;
        if (HasActiveMeasurement)
        {
            var markerItem = new MenuItem
            {
                Header = UiText.T("添加阶段标记…", "Add stage marker…"),
                Tag = "task-marker"
            };
            markerItem.Click += (_, _) => AddTaskMarker();
            yield return markerItem;
        }
    }

    private void SelectMiniSecondaryMetric(string key)
    {
        if (key == "task" && !HasActiveMeasurement) return;
        preferences.MiniSecondaryMetric = key; preferences.MiniDualMetrics = true;
        miniSecondaryDelta = null; RefreshUsageProgress(); SavePreferences(); _ = RefreshMiniHistoryAsync();
    }

    private string EffectiveMiniSecondaryMetric => preferences.MiniSecondaryMetric == "auto"
        ? ShowMiniTaskDelta || ShowMiniHistoryDelta ? "total" : HasActiveMeasurement ? "task" : "today"
        : preferences.MiniSecondaryMetric == "task" && !HasActiveMeasurement ? "today" : preferences.MiniSecondaryMetric;

    private ContextMenu BuildMiniMetricMenu(bool enterMini)
    {
        var menu = new ContextMenu();
        foreach (var item in MiniMetricItems(enterMini)) menu.Items.Add(item);
        return menu;
    }
}
