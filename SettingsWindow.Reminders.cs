using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace CopilotPulse;
internal sealed partial class SettingsWindow
{
    private void Check(string zh, string en, bool value, Action<bool> update)
    {
        var c = new CheckBox { Content = UiText.T(zh, en), IsChecked = value, Margin = new Thickness(0, 5, 0, 8) };
        c.SetResourceReference(Control.ForegroundProperty, "SkinText");
        c.Click += (_, _) => { update(c.IsChecked == true); changed(); }; body.Children.Add(c);
    }
#if ENABLE_REVIEW_HARNESS
    internal void ShowRemindersForReview()
    {
        SelectPageForReview("notifications");
    }
#endif
    private void BuildReminderSettings()
    {
        Page("notifications", "通知与提醒", "Notifications", "免打扰、每日微报、突增告警与 Webhook", "Quiet hours, daily recap, spike alerts and webhook");
        Section("通知与免打扰", "Notifications and quiet hours");
        Label(UiText.T("阈值 / 采样中断重复提醒间隔", "Threshold / interruption reminder interval"));
        int[] repeats = { 0, 60, 240, 1440 };
        Choices(new[] { UiText.T("同一事件仅一次", "Once per event"), UiText.T("每小时最多一次", "At most once per hour"), UiText.T("每4小时最多一次", "At most once per 4 hours"), UiText.T("每天最多一次", "At most once per day") }, Array.IndexOf(repeats, preferences.ReminderRepeatMinutes), i => { preferences.ReminderRepeatMinutes = repeats[i]; changed(); });
        Check("完全静默（仍显示主界面警告）", "Silent notifications (widget warnings remain)", preferences.NotificationsSilent, v => preferences.NotificationsSilent = v);
        Check("启用免打扰时段（本机时间）", "Enable quiet hours (local time)", preferences.QuietHoursEnabled, v => preferences.QuietHoursEnabled = v);
        Label(UiText.T("免打扰开始 / 结束（相同时间表示全天）", "Quiet start / end (equal hours means all day)"));
        string[] hours = Enumerable.Range(0, 24).Select(h => $"{h:00}:00").ToArray();
        Choices(hours, preferences.QuietStartHour, i => { preferences.QuietStartHour = i; changed(); });
        Choices(hours, preferences.QuietEndHour, i => { preferences.QuietEndHour = i; changed(); });
        Check("配额重置前提醒（每次重置仅一次）", "Remind before quota reset (once per reset)", preferences.ResetReminder, v => preferences.ResetReminder = v);
        int[] lead = { 1, 6, 12, 24, 48, 72, 168 };
        Choices(lead.Select(h => UiText.T($"提前 {h} 小时", $"{h} hours before reset")).ToArray(), Array.IndexOf(lead, preferences.ResetReminderHours), i => { preferences.ResetReminderHours = lead[i]; changed(); });
        Check("成功采样中断提醒（主动暂停不提醒）", "Sampling interruption reminders (except manual pauses)", preferences.SamplingReminder, v => preferences.SamplingReminder = v);
        int[] minutes = { 2, 5, 10, 15, 30, 60, 120 };
        Choices(minutes.Select(m => UiText.T($"{m} 分钟没有成功采样", $"No successful sample for {m} minutes")).ToArray(), Array.IndexOf(minutes, preferences.SamplingReminderMinutes), i => { preferences.SamplingReminderMinutes = minutes[i]; changed(); });
        Check("警告解除 / 采样恢复时通知", "Notify when warning clears / sampling resumes", preferences.RecoveryReminder, v => preferences.RecoveryReminder = v);
        Section("下班每日微报", "Daily wrap-up recap");
        Check("每日定时推送当日消耗微报（当天有消耗时触发）", "Send daily wrap-up recap when today has usage", preferences.DailyRecapEnabled, v => preferences.DailyRecapEnabled = v);
        (int Hour, int Minute, string Label)[] recapTimes = { (17, 30, "17:30"), (18, 0, "18:00"), (18, 30, "18:30"), (19, 0, "19:00"), (20, 0, "20:00"), (21, 0, "21:00"), (22, 0, "22:00") };
        int recapIdx = Array.FindIndex(recapTimes, t => t.Hour == preferences.DailyRecapHour && t.Minute == preferences.DailyRecapMinute);
        Choices(recapTimes.Select(t => UiText.T($"每日 {t.Label}", $"Daily at {t.Label}")).ToArray(), recapIdx >= 0 ? recapIdx : 2, i => { preferences.DailyRecapHour = recapTimes[i].Hour; preferences.DailyRecapMinute = recapTimes[i].Minute; changed(); });
        Section("短时突增告警", "Short-term spike alert");
        Check("短时用量突增提醒（防异常跑飞）", "Alert on sudden short-term spend spikes", preferences.SpikeAlertEnabled, v => preferences.SpikeAlertEnabled = v);
        Choices(SettingsPolicy.SpikeWindowOptions.Select(m => UiText.T($"统计最近 {m} 分钟增量", $"Over last {m} minutes")).ToArray(), Array.IndexOf(SettingsPolicy.SpikeWindowOptions, preferences.SpikeWindowMinutes), i => { preferences.SpikeWindowMinutes = SettingsPolicy.SpikeWindowOptions[i]; changed(); });
        Label(UiText.T("突增金额阈值 (USD)", "Spike threshold (USD)"));
        var spikeGrid = new Grid(); spikeGrid.ColumnDefinitions.Add(new ColumnDefinition()); spikeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var spikeBox = new TextBox { Text = preferences.SpikeAmount.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), Padding = new Thickness(8), Background = System.Windows.Media.Brushes.White, Foreground = System.Windows.Media.Brushes.Black };
        spikeGrid.Children.Add(spikeBox);
        var spikeApply = new Button { Content = UiText.T("应用突增阈值", "Apply spike"), Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(spikeApply, 1); spikeGrid.Children.Add(spikeApply); body.Children.Add(spikeGrid);
        var spikeStatus = Label("", 11);
        spikeApply.Click += (_, _) =>
        {
            if (decimal.TryParse(spikeBox.Text, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out decimal v) && v >= 0.01m && v <= 100_000m)
            {
                preferences.SpikeAmount = v;
                spikeStatus.Foreground = System.Windows.Media.Brushes.LightGreen;
                spikeStatus.Text = UiText.T("突增阈值已保存。", "Spike threshold saved.");
                changed();
            }
            else
            {
                spikeStatus.Foreground = System.Windows.Media.Brushes.OrangeRed;
                spikeStatus.Text = UiText.T("请输入 $0.01–$100,000 之间的金额。", "Enter an amount between $0.01 and $100,000.");
            }
        };
        Section("Webhook 外部通知", "Webhook notifications");
        Check("通知时发送 Webhook (JSON POST)", "Send Webhook on alerts (JSON POST)", preferences.WebhookEnabled, v => preferences.WebhookEnabled = v);
        var webhookBox = new TextBox { Text = preferences.WebhookUrl, Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 6), Background = System.Windows.Media.Brushes.White, Foreground = System.Windows.Media.Brushes.Black };
        body.Children.Add(webhookBox);
        var webhookActions = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        var saveWebhook = new Button { Content = UiText.T("保存 Webhook", "Save webhook"), Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 8, 0) };
        var testWebhook = new Button { Content = UiText.T("发送测试", "Send test"), Padding = new Thickness(10, 7, 10, 7) };
        webhookActions.Children.Add(saveWebhook); webhookActions.Children.Add(testWebhook); body.Children.Add(webhookActions);
        var webhookStatus = Label(UiText.T("仅允许 https:// 地址或本机 http://localhost；不含账户名或凭据。", "Allows https:// URLs or http://localhost only; no logins or credentials."), 10);
        saveWebhook.Click += (_, _) =>
        {
            string trimmed = webhookBox.Text.Trim();
            if (!string.IsNullOrEmpty(trimmed) && !SettingsPolicy.IsValidWebhookUrl(trimmed))
            {
                webhookStatus.Foreground = System.Windows.Media.Brushes.OrangeRed;
                webhookStatus.Text = UiText.T("地址无效：请使用 https:// 或 http://localhost。", "Invalid URL: use https:// or http://localhost.");
                return;
            }
            preferences.WebhookUrl = trimmed;
            webhookStatus.Foreground = System.Windows.Media.Brushes.LightGreen;
            webhookStatus.Text = UiText.T("Webhook 已保存。", "Webhook saved.");
            changed();
        };
        testWebhook.Click += async (_, _) =>
        {
            string trimmed = webhookBox.Text.Trim();
            if (!SettingsPolicy.IsValidWebhookUrl(trimmed))
            {
                webhookStatus.Foreground = System.Windows.Media.Brushes.OrangeRed;
                webhookStatus.Text = UiText.T("地址无效：请使用 https:// 或 http://localhost。", "Invalid URL: use https:// or http://localhost.");
                return;
            }
            preferences.WebhookUrl = trimmed;
            changed();
            testWebhook.IsEnabled = false;
            webhookStatus.Foreground = System.Windows.Media.Brushes.Khaki;
            webhookStatus.Text = UiText.T("正在发送测试 Webhook…", "Sending test webhook…");
            var (ok, msg) = await IntegrationService.SendWebhookAsync(
                trimmed,
                "test:" + DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                UiText.T("Copilot Pulse · 测试通知", "Copilot Pulse · Test notification"),
                UiText.T("Webhook 连接测试成功。", "Webhook connectivity test succeeded."),
                false,
                DateTimeOffset.UtcNow);
            if (!IsLoaded) return;
            webhookStatus.Foreground = ok ? System.Windows.Media.Brushes.LightGreen : System.Windows.Media.Brushes.OrangeRed;
            webhookStatus.Text = msg;
            testWebhook.IsEnabled = true;
        };
        Page("shortcuts", "快捷键", "Shortcuts", "随时执行常用操作", "Quick access from anywhere");
        Section("全局快捷操作", "Global shortcuts");
        Check("启用全局快捷键", "Enable global shortcuts", preferences.GlobalHotkeys, v => preferences.GlobalHotkeys = v);
        Label(UiText.T("Ctrl+Alt+T 开始/结束任务\nCtrl+Alt+M 切换迷你（返回原紧凑/完整模式）\nCtrl+Alt+R 刷新 · Ctrl+Alt+H 最近任务\n快捷键冲突会提示，也可从连接诊断检查注册状态。", "Ctrl+Alt+T Start/end task\nCtrl+Alt+M Toggle mini (restore compact/full)\nCtrl+Alt+R Refresh · Ctrl+Alt+H Recent tasks\nConflicts are reported and can be checked in Diagnostics."), 11);
    }
}
