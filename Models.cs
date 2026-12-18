using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace CopilotPulse;

public sealed class Account
{
    public string Name { get; set; } = "";
    public string Login { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Stamp { get; set; } = "";
    public decimal Cost { get; set; }
    public decimal? Limit { get; set; }
    public string LimitLabel { get; set; } = "";
    public double Percent { get; set; }
}

public sealed class ModelSpend
{
    public string Name { get; set; } = "";
    public decimal Cost { get; set; }
}

public sealed class Consumption
{
    public bool Ok { get; set; }
    public string Reason { get; set; } = "";
    public decimal Total { get; set; }
    public List<Account> Accounts { get; set; } = new();
    public List<ModelSpend> Models { get; set; } = new();
    public bool ModelSpendPartialCoverage { get; set; }
    public bool ModelSpendPriorDay { get; set; }
    public string DataRetrievedLabel { get; set; } = "";
    public DateTimeOffset FetchedAt { get; set; }
}

public sealed class Preferences
{
    public bool Topmost { get; set; } = true;
    public bool Compact { get; set; }
    public string? DisplayMode { get; set; }
    public bool ReduceMotion { get; set; }
    public double EffectIntensity { get; set; } = 1;
    public double EffectSpeed { get; set; } = 1;
    public bool PhotoBackground { get; set; }
    public string? SkinId { get; set; } = "matrix";
    public string CustomBackgroundPath { get; set; } = "";
    public double PhotoDim { get; set; } = 0.65;
    public double BayiFocusX { get; set; } = 0.755;
    public double BayiFocusY { get; set; } = 0.29;
    public double CustomFocusX { get; set; } = 0.5;
    public double CustomFocusY { get; set; } = 0.35;
    public string HistoryRange { get; set; } = "month";
    public bool HistoryChanges { get; set; }
    public int RefreshSeconds { get; set; } = 60;
    public string Language { get; set; } = "zh-CN";
    public int AnimationFps { get; set; } = 20;
    public string NumberFont { get; set; } = "skin";
    public string UpdateRepository { get; set; } = "andylu1988/copilot-pulse";
    public bool WarningEnabled { get; set; }
    public string WarningMode { get; set; } = "percent";
    public decimal WarningPercent { get; set; } = 80;
    public decimal WarningAmount { get; set; } = 1000;
    public int ReminderRepeatMinutes { get; set; } = 60;
    public bool NotificationsSilent { get; set; }
    public bool QuietHoursEnabled { get; set; }
    public int QuietStartHour { get; set; } = 22;
    public int QuietEndHour { get; set; } = 8;
    public bool ResetReminder { get; set; }
    public int ResetReminderHours { get; set; } = 24;
    public bool SamplingReminder { get; set; }
    public int SamplingReminderMinutes { get; set; } = 10;
    public bool RecoveryReminder { get; set; } = true;
    public bool SetupGuideShown { get; set; }
    public bool GlobalHotkeys { get; set; }
    public string MeasurementBaselineUtc { get; set; } = "";
    public string MiniReturnMode { get; set; } = "";
    public bool MiniShowRecordDelta { get; set; }
    public string MiniHistoryRange { get; set; } = "";
    public bool MiniDualMetrics { get; set; } = true;
    public string MiniSecondaryMetric { get; set; } = "auto";
    public bool DelayedSettlement { get; set; } = true;
    public List<string> TaskTemplates { get; set; } = new();
    public bool HideAmounts { get; set; }
    public bool GrowthPulse { get; set; } = true;
    public bool FreshnessAppearance { get; set; } = true;
    public bool DesktopLocked { get; set; }
    public bool EdgeSnap { get; set; } = true;
    public bool EdgeTuck { get; set; }
    public bool HideForFullscreen { get; set; }
    public bool CollapseZeroAccounts { get; set; } = true;
    public bool ShowModelSpend { get; set; } = true;
    public bool ShowInTaskbarWithProgress { get; set; } = true;
    public string TaskbarProgressMode { get; set; } = "";
    public bool IslandAutoExpandOnHover { get; set; } = true;
    public int IslandHoverDelayMs { get; set; } = 2000;
    public bool IslandClickToExpand { get; set; } = true;
    public string IslandPrimaryMetric { get; set; } = "total";
    public string IslandSlot2 { get; set; } = "today";
    public string IslandSlot3 { get; set; } = "model";
    public double IslandLeft { get; set; } = -1;
    public double IslandTop { get; set; } = -1;
    public double MiniLeft { get; set; } = -1;
    public double MiniTop { get; set; } = -1;
    public bool IslandGlowRing { get; set; } = true;
    public bool AutoSkinByTime { get; set; }
    public string DaySkinId { get; set; } = "eink";
    public string NightSkinId { get; set; } = "matrix";
    public int DayStartHour { get; set; } = 8;
    public int NightStartHour { get; set; } = 19;
    public bool DailyRecapEnabled { get; set; }
    public int DailyRecapHour { get; set; } = 18;
    public int DailyRecapMinute { get; set; } = 30;
    public bool IdleTaskReminder { get; set; } = true;
    public string DigestEquivalentUnit { get; set; } = "latte";
    public bool SpikeAlertEnabled { get; set; }
    public int SpikeWindowMinutes { get; set; } = 15;
    public decimal SpikeAmount { get; set; } = 15m;
    public bool ExportStatusSummary { get; set; }
    public bool WebhookEnabled { get; set; }
    public string WebhookUrl { get; set; } = "";
    public bool WebViewColdSleep { get; set; }
    public string LastSeenVersion { get; set; } = "";
    public double Left { get; set; } = -1;
    public double Top { get; set; } = -1;
}

public static class Store
{
    public static Func<string> DataDirectoryProvider { get; set; } = () => DataStorage.SharedDirectory;
    public static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };
    public static T? Read<T>(string name) => ReadFrom<T>(DataDirectoryProvider(), name);
    public static void Write<T>(string name, T value) => WriteTo(DataDirectoryProvider(), name, value);
    public static T? ReadFrom<T>(string directory, string name)
    {
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(directory, name)), Json); } catch { return default; }
    }
    public static void WriteTo<T>(string directory, string name, T value)
    {
        string? staging = null;
        bool moved = false;
        try
        {
            Directory.CreateDirectory(directory);
            string file = Path.Combine(directory, name);
            string temp = Path.Combine(directory, $"{name}.{Guid.NewGuid():N}.tmp");
            staging = temp;
            File.WriteAllText(temp, JsonSerializer.Serialize(value, Json));
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    File.Move(temp, file, true);
                    moved = true;
                    return;
                }
                catch (Exception e) when ((e is IOException or UnauthorizedAccessException) && attempt < 2)
                {
                    System.Threading.Thread.Sleep(20);
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        finally
        {
            if (!moved && staging != null)
            {
                try { if (File.Exists(staging)) File.Delete(staging); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
