using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace CopilotPulse;
public partial class MainWindow
{
    private InsightsWindow? insightsWindow;
    private DiagnosticsWindow? diagnosticsWindow;
    private System.Windows.Controls.Button? diagnosticEntry;
    private ReminderState reminderState = new();
    private DateTimeOffset remindersDue, samplingWatchStarted = DateTimeOffset.UtcNow;
    private string notificationState = "", hotkeyStatus = "";
    private HwndSource? hotkeySource;
    private readonly List<int> registeredHotkeys = new();
    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    private void InitializeOperations()
    {
        reminderState = App.Demo || App.Smoke ? new() : Store.Read<ReminderState>("reminders.json") ?? new();
        reminderState.Sent ??= new();
        ConfigureHotkeys();
        var actions = new System.Windows.Controls.WrapPanel();
        diagnosticEntry = InsightUi.Button(UiText.T("连接诊断", "Connection diagnostics"), () => OpenInsights(2)); actions.Children.Add(diagnosticEntry);
        if (EmptyState.Child is System.Windows.Controls.Panel panel) panel.Children.Add(actions);
    }
    internal void OpenDiagnosticLogin() => OpenSource(this, new RoutedEventArgs());
    internal void RefreshDiagnosticSource() => RefreshNow(this, new RoutedEventArgs());
    internal int ForecastRefreshSeconds => preferences.RefreshSeconds;
    internal Preferences ForecastPreferences => preferences;
    private void OpenUsageForecast(object sender, RoutedEventArgs e) => OpenInsights(1);
    private void OpenMonthlyActivity(object sender, RoutedEventArgs e) => OpenInsights(3);
    private void OpenInsights(int tab = 0)
    {
        if (tab == 2) { OpenDiagnostics(); return; }
        if (AmountDetailsHidden()) return;
        if (insightsWindow != null) { insightsWindow.Show(); insightsWindow.Activate(); insightsWindow.SelectPage(tab); _ = insightsWindow.ReloadAsync(); return; }
        insightsWindow = new InsightsWindow(measurementTasks,
            () => Task.Run<IReadOnlyList<HistoryFrame>>(() => demoHistory ?? history?.ReadAll() ?? Array.Empty<HistoryFrame>()),
            () => data, BuildDiagnosticReport, tab, LoadActivityAsync) { Owner = this };
        insightsWindow.Closed += (_, _) => insightsWindow = null;
        insightsWindow.Show();
    }
    private void OpenDiagnostics()
    {
        if (diagnosticsWindow != null) { diagnosticsWindow.Show(); diagnosticsWindow.Activate(); return; }
        diagnosticsWindow = new DiagnosticsWindow(BuildDiagnosticReport) { Owner = this };
        diagnosticsWindow.Closed += (_, _) => diagnosticsWindow = null;
        diagnosticsWindow.Show();
    }
    private void ToggleSampling()
    {
        paused = !paused; samplingWatchStarted = DateTimeOffset.UtcNow;
        RecordSamplingEvent(paused ? "paused" : "resumed"); SetStatus(status);
        if (paused) StatusLabel.Text = UiText.T("自动刷新已暂停", "Auto refresh paused");
        else nextRefresh = DateTimeOffset.Now;
        if (tray != null) { var old = tray.ContextMenuStrip; tray.ContextMenuStrip = BuildTrayMenu(); old?.Dispose(); }
        UpdateTimestamp();
        UpdateMainTimerInterval();
    }
    private void ConfigureHotkeys()
    {
        ReleaseHotkeys();
        if (App.Demo || App.Smoke || !IsLoaded) { hotkeyStatus = ""; return; }
        var handle = new WindowInteropHelper(this).Handle;
        hotkeySource = HwndSource.FromHwnd(handle); hotkeySource?.AddHook(HotkeyMessage);
        var failed = new List<string>();
        if (RegisterHotKey(handle, 4105, 0x4003, 0x50)) registeredHotkeys.Add(4105);
        if (!preferences.GlobalHotkeys) return;
        foreach (var pair in new[] { (4101, 0x54, "Ctrl+Alt+T"), (4102, 0x4D, "Ctrl+Alt+M"), (4103, 0x52, "Ctrl+Alt+R"), (4104, 0x48, "Ctrl+Alt+H") })
            if (RegisterHotKey(handle, pair.Item1, 0x4003, (uint)pair.Item2)) registeredHotkeys.Add(pair.Item1); else failed.Add(pair.Item3);
        hotkeyStatus = failed.Count == 0 ? "OK" : string.Join(", ", failed);
        if (failed.Count > 0) MessageBox.Show(this, UiText.T("以下快捷键已被其他程序占用：", "These shortcuts are already registered by another app: ") + hotkeyStatus, "Copilot Pulse");
    }
    private void ReleaseHotkeys()
    {
        var handle = new WindowInteropHelper(this).Handle;
        foreach (int id in registeredHotkeys) UnregisterHotKey(handle, id);
        registeredHotkeys.Clear(); hotkeySource?.RemoveHook(HotkeyMessage); hotkeySource = null;
    }
    private IntPtr HotkeyMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != 0x312 || closing) return IntPtr.Zero;
        int id = wParam.ToInt32(); if (!registeredHotkeys.Contains(id)) return IntPtr.Zero;
        handled = true;
        Dispatcher.BeginInvoke(new Action(() => {
            if (id == 4105) RestoreDesktopInteraction();
            else if (id == 4101) { Show(); Activate(); ToggleRecordPoint(this, new RoutedEventArgs()); }
            else if (id == 4102) SetDisplayMode(preferences.DisplayMode == "mini" ? preferences.MiniReturnMode : "mini");
            else if (id == 4103) RefreshNow(this, new RoutedEventArgs());
            else if (id == 4104) { Show(); Activate(); OpenTasks(this, new RoutedEventArgs()); }
        })); return IntPtr.Zero;
    }
    private void EvaluateReminders(bool force = false)
    {
        var now = DateTimeOffset.UtcNow;
        if (App.Demo || App.Smoke || tray == null || closing || (!force && now < remindersDue)) return;
        remindersDue = now.AddSeconds(30);
        decimal? budgetRemPct = data?.Ok == true && QuotaForecasting.PacingWithDefault(data, preferences, now) is { } p
            ? Math.Max(0m, (1m - p.UsedRatio) * 100m)
            : null;
        var result = ReminderCoordinator.Evaluate(
            new ReminderEvaluationInput(data, WarningText.Text, now, samplingWatchStarted, paused, TimeZoneInfo.Local, recentSpikeDelta, miniTodayDelta, todayPeakHour, budgetRemPct),
            reminderState,
            preferences,
            usageWarnings);
        foreach (var note in result.Notifications)
        {
            tray.ShowBalloonTip(7000, "Copilot Pulse · " + note.Title, note.Body, note.IsWarning ? Forms.ToolTipIcon.Warning : Forms.ToolTipIcon.Info);
            if (preferences.WebhookEnabled && SettingsPolicy.IsValidWebhookUrl(preferences.WebhookUrl))
                _ = IntegrationService.SendWebhookAsync(preferences.WebhookUrl, note.Key, note.Title, note.Body, note.IsWarning, now);
        }
        notificationState = result.StatusLabel;
        if (result.StateDirty) Store.Write("reminders.json", reminderState);
    }

    internal void ExportStatusSummaryIfEnabled()
    {
        if (App.Demo || App.Smoke || !preferences.ExportStatusSummary) return;
        try
        {
            var activeTask = measurementTasks?.Tasks.SingleOrDefault(t => t.EndUtc == null);
            bool warningActive = data != null && usageWarnings.Active(data, preferences).Count > 0;
            var snapshot = IntegrationService.BuildStatusSummary(
                data,
                paused ? "paused" : status,
                preferences,
                miniTodayDelta,
                recentBurnRatePerHour,
                activeTask,
                miniBaselineDelta,
                warningActive,
                DateTimeOffset.UtcNow);
            IntegrationService.WriteStatusSummary(App.DataDirectory, snapshot);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    private async Task<DiagnosticReport> BuildDiagnosticReport()
    {
        var checks = new List<DiagnosticCheck>();
        void Add(string zh, string en, string state, string zDetail, string eDetail) => checks.Add(new(UiText.T(zh, en), state, UiText.T(zDetail, eDetail)));
        Add("系统时区", "System timezone", "OK", "按 Windows 系统时区显示，配额按 UTC 月重置。", "Display follows Windows timezone; quota resets by UTC month.");
        Add("处理器架构与能效优化", "Architecture and power profile", "OK", PlatformRuntime.OptimizationSummary(false), PlatformRuntime.OptimizationSummary(true));
        bool initialized = App.Demo, source = App.Demo, signedIn = App.Demo;
        try
        {
            if (monitor != null)
            {
                var diagnosticsTask = monitor.GetDiagnosticsAsync();
                var raw = await diagnosticsTask.WaitAsync(TimeSpan.FromSeconds(5));
                var json = JsonSerializer.SerializeToElement(raw);
                bool Read(string key) => json.TryGetProperty(key, out var prop) && prop.ValueKind == JsonValueKind.True;
                initialized = Read("initialized"); source = Read("sourcePage");
                signedIn = source && status == "live";
            }
        }
        catch (Exception e) when (e is TimeoutException or InvalidOperationException or COMException or TaskCanceledException) { }
        Add("浏览器会话", "Browser session", initialized ? "OK" : "ERROR", initialized ? "内嵌浏览器已初始化。" : "浏览器未就绪。请检查 WebView2 Runtime，或重启后重试。", initialized ? "Embedded browser initialized." : "Browser not ready. Check WebView2 Runtime or restart.");
        Add("登录与数据页面", "Sign-in and source page", signedIn ? "OK" : "WARN", signedIn ? "已成功读取数据；登录无需导出账号信息。" : "请点击下方登录，完成公司账号验证，并确认 Consumption 标签。", signedIn ? "A source reading succeeded; account details are not exported." : "Use Sign in below, complete company authentication and check Consumption.");
        bool fresh = App.Demo || data != null && DateTimeOffset.UtcNow - data.FetchedAt < TimeSpan.FromSeconds(Math.Max(180, preferences.RefreshSeconds * 3 + 30));
        Add("采样与页面刷新", "Sampling and page refresh", !paused && fresh ? "OK" : "WARN", paused ? "自动采样已暂停。可从托盘恢复。" : fresh ? "已收到近期成功采样。源页面仍可能滞后。" : "最近采样延迟。请立即刷新并检查网络或登录状态。", paused ? "Automatic sampling is paused. Resume from the tray." : fresh ? "Recent successful sample received. The source page may still lag." : "Samples delayed. Refresh and check network or sign-in.");
        bool writable = true;
        if (!App.Demo) try { string probe = Path.Combine(App.DataDirectory, ".diagnostic-" + Guid.NewGuid().ToString("N")); File.WriteAllText(probe, "probe"); File.Delete(probe); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { writable = false; }
        Add("本机数据存储", "Local data storage", writable && taskStorageError.Length == 0 && history?.LastError == null ? "OK" : "ERROR", writable && taskStorageError.Length == 0 && history?.LastError == null ? "数据目录可写，现有历史与任务未报告错误。" : "存储不可写或历史/任务读取异常。检查磁盘和权限，保留原始文件。", writable && taskStorageError.Length == 0 && history?.LastError == null ? "Data folder writable; no history or task error reported." : "Storage unavailable or history/tasks unreadable. Check disk and permissions; retain original files.");
        Add("全局快捷键", "Global shortcuts", hotkeyStatus is "" or "OK" ? "OK" : "WARN", !preferences.GlobalHotkeys ? "未启用，可在设置中选择启用。" : hotkeyStatus == "OK" ? "四个快捷键已注册。" : "部分快捷键冲突，请关闭占用它们的程序后重新启用。", !preferences.GlobalHotkeys ? "Disabled. Enable from Settings." : hotkeyStatus == "OK" ? "Four shortcuts registered." : "Some shortcuts conflict. Disable the conflicting app then re-enable shortcuts.");
        var tuck = DesktopTuckDiagnostic();
        Add("桌面靠边收纳", "Desktop edge tuck", tuck.State, tuck.Zh, tuck.En);
        return new(DateTimeOffset.UtcNow, UpdatePolicy.Current.ToString(), TimeZoneInfo.Local.Id, App.Demo, checks);
    }
    private (string State, string Zh, string En) DesktopTuckDiagnostic()
    {
        if (!IsLoaded || !IsVisible)
            return ("WARN", "窗口当前不可见，无法测量靠边收纳。", "The widget is not visible; edge-tuck geometry cannot be measured.");
        try
        {
            var handle = new WindowInteropHelper(this).Handle;
            var area = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
            var origin = PointToScreen(new Point());
            var dpi = VisualTreeHelper.GetDpi(this);
            double left = Math.Round(origin.X - area.Left);
            double right = Math.Round(area.Right - (origin.X + ActualWidth * dpi.DpiScaleX));
            double top = Math.Round(origin.Y - area.Top);
            double bottom = Math.Round(area.Bottom - (origin.Y + ActualHeight * dpi.DpiScaleY));
            double idle = Math.Max(0, (DateTimeOffset.UtcNow - desktopIdle).TotalSeconds);
            bool child = OwnedWindows.Cast<Window>().Any(w => w.IsVisible);
            string reason;
            string state;
            if (tucked) { state = "OK"; reason = UiText.T("已收纳，边条可展开。", "Tucked; the strip can reveal it."); }
            else if (!preferences.EdgeTuck) { state = "WARN"; reason = UiText.T("自动收纳未启用。", "Automatic tuck is disabled."); }
            else if (preferences.DesktopLocked) { state = "WARN"; reason = UiText.T("位置已锁定。", "Position is locked."); }
            else if (clickThrough) { state = "WARN"; reason = UiText.T("鼠标穿透已开启。", "Click-through is enabled."); }
            else if (!IsVisible) { state = "WARN"; reason = UiText.T("窗口已隐藏。", "The widget is hidden."); }
            else if (IsMouseOver) { state = "WARN"; reason = UiText.T("鼠标仍在窗口上。", "The pointer is over the widget."); }
            else if (child) { state = "WARN"; reason = UiText.T("有子窗口打开。", "A child window is open."); }
            else if (idle < 3) { state = "WARN"; reason = UiText.T($"等待鼠标移开（还需约 {3 - idle:0.0} 秒）。", $"Waiting for the pointer to leave (about {3 - idle:0.0}s)."); }
            else if (Math.Abs(left) >= 4 && Math.Abs(right) >= 4) { state = "WARN"; reason = UiText.T("窗口尚未贴住左/右边缘。", "The widget is not aligned to a left or right edge."); }
            else { state = "OK"; reason = UiText.T("满足自动收纳条件。", "Automatic tuck conditions are met."); }
            string zh = $"工作区 {area.Width}×{area.Height}px · DPI {dpi.DpiScaleX:0.##}×{dpi.DpiScaleY:0.##} · 左/右/上/下边距 {left:0}/{right:0}/{top:0}/{bottom:0}px · 鼠标闲置 {idle:0.0}s · 收纳={tucked} · 已锁定={preferences.DesktopLocked} · 穿透={clickThrough} · 鼠标悬停={IsMouseOver} · 子窗口={child} · 原因：{reason}";
            string en = $"Work area {area.Width}×{area.Height}px · DPI {dpi.DpiScaleX:0.##}×{dpi.DpiScaleY:0.##} · edge margins L/R/T/B {left:0}/{right:0}/{top:0}/{bottom:0}px · pointer idle {idle:0.0}s · tucked={tucked} · locked={preferences.DesktopLocked} · click-through={clickThrough} · hover={IsMouseOver} · child={child} · reason: {reason}";
            return (state, zh, en);
        }
        catch (InvalidOperationException)
        {
            return ("WARN", "窗口句柄尚未就绪，无法测量靠边收纳。", "The window handle is not ready; edge-tuck geometry cannot be measured.");
        }
    }
}
