using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml.Linq;
using Xunit;

namespace CopilotPulse.Tests;

public sealed class SettingsAndUpdateTests : IDisposable
{
    private readonly TestWorkspace ws = new();
    private static readonly string ValidDigest = "sha256:" + new string('a', 64);
    private static string SampleReleaseUrlFor(string version) => $"https://github.com/andylu_microsoft/copilot-pulse/releases/download/v{version}/CopilotPulse-Setup-{version}-x64.exe";

    public void Dispose() => ws.Dispose();

    private static string SingleReleaseJson(string version, string url, string digest, bool preview = false) =>
        JsonSerializer.Serialize(new
        {
            draft = false,
            prerelease = preview,
            tag_name = "v" + version,
            assets = new[] { new { name = "CopilotPulse-Setup-" + version + "-x64.exe", browser_download_url = url, digest, size = 1024 } }
        });

    private static string DualReleaseJson(string version, bool includeX64, bool includeArm64)
    {
        var list = new System.Collections.Generic.List<object>();
        if (includeX64) list.Add(new { name = $"CopilotPulse-Setup-{version}-x64.exe", browser_download_url = $"https://github.com/andylu1988/copilot-pulse/releases/download/v{version}/CopilotPulse-Setup-{version}-x64.exe", digest = ValidDigest, size = 2048 });
        if (includeArm64) list.Add(new { name = $"CopilotPulse-Setup-{version}-arm64.exe", browser_download_url = $"https://github.com/andylu1988/copilot-pulse/releases/download/v{version}/CopilotPulse-Setup-{version}-arm64.exe", digest = ValidDigest, size = 2048 });
        return JsonSerializer.Serialize(new { draft = false, prerelease = false, tag_name = "v" + version, assets = list });
    }

    [Fact]
    public void PreferencesAndDesktopAppearanceSerializationAndNormalization()
    {
        var p = new Preferences();
        Assert.False(p.MiniShowRecordDelta);
        Assert.True(p.FreshnessAppearance);
        Assert.Equal("month", p.HistoryRange);

        var desktop = JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(new Preferences
        {
            FreshnessAppearance = false, EdgeSnap = true, EdgeTuck = true, MiniDualMetrics = true, MiniSecondaryMetric = "7d", GrowthPulse = false
        }))!;
        Assert.False(desktop.FreshnessAppearance);
        Assert.True(desktop.EdgeSnap);
        Assert.True(desktop.EdgeTuck);
        Assert.True(desktop.MiniDualMetrics);
        Assert.Equal("7d", desktop.MiniSecondaryMetric);
        Assert.False(desktop.GrowthPulse);

        var miniRecordPreferences = new Preferences
        {
            MeasurementBaselineUtc = new DateTimeOffset(2026, 10, 20, 16, 30, 0, TimeSpan.Zero).ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            MiniShowRecordDelta = true
        };
        SettingsPolicy.Normalize(miniRecordPreferences);
        var restoredMini = JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(miniRecordPreferences), Store.Json)!;
        Assert.True(restoredMini.MiniShowRecordDelta);
        Assert.True(DateTimeOffset.TryParse(restoredMini.MeasurementBaselineUtc, out _));

        foreach (string miniRange in new[] { "today", "24h", "7d", "month", "2026-09" })
        {
            var selection = JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(new Preferences { MiniHistoryRange = miniRange, MiniDualMetrics = true }))!;
            SettingsPolicy.Normalize(selection);
            Assert.Equal(miniRange, selection.MiniHistoryRange);
            Assert.True(selection.MiniDualMetrics);
        }

        var taskPrimary = new Preferences { MiniShowRecordDelta = true, MiniHistoryRange = "7d" };
        SettingsPolicy.Normalize(taskPrimary);
        Assert.Equal("", taskPrimary.MiniHistoryRange);

        var restoredView = JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(new Preferences { HistoryRange = "2026-09", HistoryChanges = true }))!;
        Assert.Equal("2026-09", restoredView.HistoryRange);
        Assert.True(restoredView.HistoryChanges);

        var miniLegacy = new Preferences { DisplayMode = "mini", Compact = true };
        SettingsPolicy.Normalize(miniLegacy);
        Assert.Equal("compact", miniLegacy.MiniReturnMode);
        miniLegacy.MiniReturnMode = "full";
        SettingsPolicy.Normalize(miniLegacy);
        Assert.Equal("full", miniLegacy.MiniReturnMode);
    }

    [Fact]
    public void SettingsNormalizationAndUsageWarnings()
    {
        var options = new Preferences { RefreshSeconds = 120, AnimationFps = 60, Language = "en", WarningEnabled = true };
        SettingsPolicy.Normalize(options);
        Assert.Equal(120, options.RefreshSeconds);
        Assert.Equal(60, options.AnimationFps);
        Assert.Equal("en", options.Language);

        var bad = new Preferences { RefreshSeconds = 1, AnimationFps = 0, Language = "invalid", WarningPercent = 101, WarningAmount = -1 };
        SettingsPolicy.Normalize(bad);
        Assert.Equal(60, bad.RefreshSeconds);
        Assert.Equal(20, bad.AnimationFps);
        Assert.Equal("zh-CN", bad.Language);
        Assert.Equal(100m, bad.WarningPercent);
        Assert.Equal(0.01m, bad.WarningAmount);

        var warns = new UsageWarnings();
        var sample = new Consumption
        {
            Ok = true, Total = 80, FetchedAt = DateTimeOffset.Now,
            Accounts = new() { new Account { Name = "known", Cost = 80, Limit = 100 }, new Account { Name = "unknown", Cost = 10000, Limit = null, Percent = 99 } }
        };
        Assert.Equal(new[] { "known\n" }, warns.Active(sample, options));
        Assert.True(warns.ShouldNotify(sample, options));
        Assert.False(warns.ShouldNotify(sample, options));

        options.WarningPercent = 90;
        Assert.False(warns.ShouldNotify(sample, options));
        options.WarningMode = "amount";
        options.WarningAmount = 80;
        Assert.True(warns.ShouldNotify(sample, options));
        options.WarningEnabled = false;
        Assert.Empty(warns.Active(sample, options));
        Assert.False(warns.ShouldNotify(sample, options));
        options.WarningEnabled = true;
        sample.FetchedAt = DateTimeOffset.Now.AddMonths(-1);
        Assert.Empty(warns.Active(sample, options));

        var persisted = JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(options))!;
        Assert.Equal("en", persisted.Language);
        Assert.Equal(60, persisted.AnimationFps);
        Assert.Equal(80m, persisted.WarningAmount);

        Assert.Equal(20m, SettingsPolicy.QuotaPercent(new Account { Cost = 200, Limit = 1000 }));
        Assert.Null(SettingsPolicy.QuotaPercent(new Account { Cost = 200, Percent = 50 }));

        options.NumberFont = "bogus";
        SettingsPolicy.Normalize(options);
        Assert.Equal("skin", options.NumberFont);
        foreach (string font in SettingsPolicy.NumberFonts)
        {
            options.NumberFont = font;
            SettingsPolicy.Normalize(options);
            Assert.Equal(font, options.NumberFont);
        }
    }

    [Fact]
    public void SharedVersionConsistencyAndUpdatePolicyParsing()
    {
        string repoRoot = TestWorkspace.FindRepoRoot();
        var propsXml = XDocument.Load(Path.Combine(repoRoot, "Directory.Build.props"));
        var declaredVersion = Version.Parse(propsXml.Descendants("Version").Single().Value);
        Assert.Equal(UpdatePolicy.NormalizeVersion(declaredVersion), UpdatePolicy.Current);

        var mainProjectXml = XDocument.Load(Path.Combine(repoRoot, "CopilotPulse.csproj"));
        var testProjectXml = XDocument.Load(Path.Combine(repoRoot, "tests/CopilotPulse.Tests/CopilotPulse.Tests.csproj"));
        Assert.False(mainProjectXml.Descendants("Version").Any());
        Assert.False(testProjectXml.Descendants("Version").Any());

        string installerScript = File.ReadAllText(Path.Combine(repoRoot, "installer/CopilotPulse.iss"));
        Assert.Contains($"#define AppVersion \"{declaredVersion}\"", installerScript);
        Assert.Equal("1.11.2", UpdatePolicy.NormalizeVersion(new Version(1, 11, 2, 0)).ToString());
        Assert.False(UpdatePolicy.InstalledVersionMatches(ws.SubPath("CopilotPulse.exe"), declaredVersion));

        var nextVersion = new Version(UpdatePolicy.Current.Major, UpdatePolicy.Current.Minor + 1, 0);
        string nextStr = nextVersion.ToString();
        Assert.Equal(nextVersion, UpdatePolicy.Parse(SingleReleaseJson(nextStr, SampleReleaseUrlFor(nextStr), ValidDigest), "andylu_microsoft/copilot-pulse", UpdatePolicy.Current, Architecture.X64, Architecture.X64)?.Version);
        Assert.Null(UpdatePolicy.Parse(SingleReleaseJson("1.15.0", SampleReleaseUrlFor("1.15.0"), ValidDigest), "andylu_microsoft/copilot-pulse", new Version(1, 15, 0)));
        Assert.Null(UpdatePolicy.Parse(SingleReleaseJson("1.15.0", SampleReleaseUrlFor("1.15.0"), ValidDigest), "andylu_microsoft/copilot-pulse", new Version(2, 0, 0)));
        Assert.Null(UpdatePolicy.Parse(SingleReleaseJson(nextStr, SampleReleaseUrlFor(nextStr), ValidDigest, true), "andylu_microsoft/copilot-pulse", UpdatePolicy.Current));

        Assert.Throws<InvalidDataException>(() => UpdatePolicy.Parse(SingleReleaseJson(nextStr, "https://evil.test/setup.exe", ValidDigest), "andylu_microsoft/copilot-pulse", UpdatePolicy.Current, Architecture.X64, Architecture.X64));
        Assert.Throws<InvalidDataException>(() => UpdatePolicy.Parse(SingleReleaseJson(nextStr, SampleReleaseUrlFor(nextStr), ""), "andylu_microsoft/copilot-pulse", UpdatePolicy.Current, Architecture.X64, Architecture.X64));

        Assert.Equal($"CopilotPulse-Setup-{nextStr}-arm64.exe", UpdatePolicy.Parse(DualReleaseJson(nextStr, true, true), "andylu1988/copilot-pulse", UpdatePolicy.Current, Architecture.Arm64, Architecture.Arm64)?.AssetName);
        Assert.Equal($"CopilotPulse-Setup-{nextStr}-arm64.exe", UpdatePolicy.Parse(DualReleaseJson(nextStr, true, true), "andylu1988/copilot-pulse", UpdatePolicy.Current, Architecture.Arm64, Architecture.X64)?.AssetName);
        Assert.Equal($"CopilotPulse-Setup-{nextStr}-x64.exe", UpdatePolicy.Parse(DualReleaseJson(nextStr, true, false), "andylu1988/copilot-pulse", UpdatePolicy.Current, Architecture.Arm64, Architecture.X64)?.AssetName);
        Assert.Equal($"CopilotPulse-Setup-{nextStr}-x64.exe", UpdatePolicy.Parse(DualReleaseJson(nextStr, true, true), "andylu1988/copilot-pulse", UpdatePolicy.Current, Architecture.X64, Architecture.X64)?.AssetName);
        Assert.Throws<InvalidDataException>(() => UpdatePolicy.Parse(DualReleaseJson(nextStr, true, false), "andylu1988/copilot-pulse", UpdatePolicy.Current, Architecture.Arm64, Architecture.Arm64));
    }

    [Fact]
    public async Task PlatformRuntimeUpdateHashAndAutoUpdateStateMachine()
    {
        Assert.Contains("原生性能优化版", PlatformRuntime.RuntimeBadge(Architecture.Arm64, Architecture.Arm64, false));
        Assert.Contains("Native Optimized", PlatformRuntime.RuntimeBadge(Architecture.Arm64, Architecture.Arm64, true));
        Assert.Contains("仿真", PlatformRuntime.RuntimeBadge(Architecture.X64, Architecture.Arm64, false));
        Assert.Contains("Emulated", PlatformRuntime.RuntimeBadge(Architecture.X64, Architecture.Arm64, true));
        Assert.Equal(0, PlatformRuntime.EffectiveFps(60, false, true, true, Architecture.Arm64, false, false));
        Assert.Equal(0, PlatformRuntime.EffectiveFps(60, true, false, false, Architecture.Arm64, false, false));
        Assert.Equal(60, PlatformRuntime.EffectiveFps(60, false, false, false, Architecture.Arm64, false, false));
        Assert.Equal(15, PlatformRuntime.EffectiveFps(60, false, true, false, Architecture.Arm64, false, true));
        Assert.Equal(24, PlatformRuntime.EffectiveFps(60, false, true, false, Architecture.Arm64, true, false));
        Assert.Equal(20, PlatformRuntime.EffectiveFps(60, true, true, false, Architecture.Arm64, false, false));
        Assert.Equal(1.0, PlatformRuntime.MatrixScale(220, 120, true, Architecture.Arm64, true, false), 3);
        Assert.Equal(0.75, PlatformRuntime.MatrixScale(880, 720, false, Architecture.Arm64, false, false), 3);
        Assert.Equal(0.65, PlatformRuntime.MatrixScale(880, 720, false, Architecture.Arm64, true, false), 3);
        Assert.Equal(0.6, PlatformRuntime.MatrixScale(880, 720, false, Architecture.Arm64, true, true), 3);

        string hashFile = ws.SubPath("hash-check.bin");
        File.WriteAllText(hashFile, "verified installer test");
        string expectedHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(hashFile)));
        await UpdatePolicy.VerifyAsync(hashFile, expectedHash);
        await Assert.ThrowsAsync<InvalidDataException>(() => UpdatePolicy.VerifyAsync(hashFile, new string('0', 64)));

        var autoNow = new DateTimeOffset(2026, 10, 11, 12, 0, 0, TimeSpan.FromHours(8));
        var nextVersion = new Version(UpdatePolicy.Current.Major, UpdatePolicy.Current.Minor + 1, 0);
        var afterNextVersion = new Version(nextVersion.Major, nextVersion.Minor + 1, 0);
        var candidate = UpdatePolicy.Parse(SingleReleaseJson(nextVersion.ToString(), SampleReleaseUrlFor(nextVersion.ToString()), ValidDigest), "andylu_microsoft/copilot-pulse", UpdatePolicy.Current, Architecture.X64, Architecture.X64)!;
        var autoState = new AutoUpdateState();
        Assert.True(AutoUpdatePolicy.CheckDue(autoState, autoNow));
        autoState.LastAttemptUtc = autoNow;
        Assert.False(AutoUpdatePolicy.CheckDue(autoState, autoNow.AddMinutes(59)));
        Assert.True(AutoUpdatePolicy.CheckDue(autoState, autoNow.AddHours(1)));
        Assert.True(AutoUpdatePolicy.CheckDue(autoState, autoNow.AddHours(-1)));

        AutoUpdatePolicy.Observe(autoState, candidate, candidate.Repository, autoNow);
        Assert.Equal(TimeSpan.Zero, autoState.FirstSeenUtc!.Value.Offset);
        Assert.False(AutoUpdatePolicy.InstallDue(autoState, candidate, autoNow.AddHours(48).AddTicks(-1), true));
        Assert.True(AutoUpdatePolicy.InstallDue(autoState, candidate, autoNow.AddHours(48), true));
        Assert.False(AutoUpdatePolicy.InstallDue(autoState, candidate, autoNow.AddDays(3), false));
        Assert.True(AutoUpdatePolicy.InstallDue(autoState, candidate, autoNow.AddHours(48).ToOffset(TimeSpan.FromHours(-7)), true));

        var resumed = JsonSerializer.Deserialize<AutoUpdateState>(JsonSerializer.Serialize(autoState))!;
        AutoUpdatePolicy.Observe(resumed, candidate, candidate.Repository, autoNow.AddDays(1));
        Assert.Equal(autoState.FirstSeenUtc, resumed.FirstSeenUtc);
        resumed.Acknowledged = true;
        Assert.False(AutoUpdatePolicy.InstallDue(resumed, candidate, autoNow.AddDays(3), true));
        var acknowledged = JsonSerializer.Deserialize<AutoUpdateState>(JsonSerializer.Serialize(resumed))!;
        Assert.True(acknowledged.Acknowledged);
        AutoUpdatePolicy.Observe(acknowledged, candidate with { Version = afterNextVersion }, candidate.Repository, autoNow.AddDays(3));
        Assert.False(acknowledged.Acknowledged);
        Assert.Equal(autoNow.AddDays(3).ToUniversalTime(), acknowledged.FirstSeenUtc);
        Assert.False(AutoUpdatePolicy.InstallDue(acknowledged, candidate, autoNow.AddDays(6), true));
        AutoUpdatePolicy.Observe(acknowledged, null, candidate.Repository, autoNow.AddDays(4));
        Assert.Equal("", acknowledged.Version);
        Assert.Null(acknowledged.FirstSeenUtc);
    }

    [Fact]
    public void WebViewRecoveryBackoffStagingCleanupAndRuntimeCopyExclusions()
    {
        var recoveryPolicy = new WebViewRecoveryPolicy();
        var rNow = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
        Assert.True(recoveryPolicy.CanAttemptRecovery(rNow, false));
        Assert.False(recoveryPolicy.RecordProcessFailure(rNow));
        Assert.False(recoveryPolicy.CanAttemptRecovery(rNow.AddSeconds(14), false));
        Assert.True(recoveryPolicy.CanAttemptRecovery(rNow.AddSeconds(15), false));
        Assert.False(recoveryPolicy.RecordProcessFailure(rNow.AddSeconds(15)));
        Assert.False(recoveryPolicy.CanAttemptRecovery(rNow.AddSeconds(44), false));
        Assert.True(recoveryPolicy.CanAttemptRecovery(rNow.AddSeconds(45), false));
        Assert.False(recoveryPolicy.RecordProcessFailure(rNow.AddSeconds(45)));
        Assert.False(recoveryPolicy.CanAttemptRecovery(rNow.AddSeconds(104), false));
        Assert.True(recoveryPolicy.CanAttemptRecovery(rNow.AddSeconds(105), false));
        Assert.False(recoveryPolicy.RecordProcessFailure(rNow.AddSeconds(105)));
        Assert.False(recoveryPolicy.CanAttemptRecovery(rNow.AddSeconds(224), false));
        Assert.True(recoveryPolicy.CanAttemptRecovery(rNow.AddSeconds(225), false));
        Assert.True(recoveryPolicy.CanAttemptRecovery(rNow, false));
        Assert.True(recoveryPolicy.RecordProcessFailure(rNow.AddSeconds(225)));
        Assert.True(recoveryPolicy.AutoRecoveryExhausted);
        Assert.False(recoveryPolicy.CanAttemptRecovery(rNow.AddHours(10), false));
        Assert.True(recoveryPolicy.CanAttemptRecovery(rNow.AddSeconds(226), true));
        recoveryPolicy.ResetForManualRetry();
        Assert.Equal(0, recoveryPolicy.ConsecutiveFailures);
        Assert.False(recoveryPolicy.AutoRecoveryExhausted);
        Assert.True(recoveryPolicy.CanAttemptRecovery(rNow.AddSeconds(226), false));
        recoveryPolicy.RecordProcessFailure(rNow.AddSeconds(226));
        recoveryPolicy.RecordHealthy();
        Assert.Equal(0, recoveryPolicy.ConsecutiveFailures);
        Assert.True(recoveryPolicy.CanAttemptRecovery(rNow.AddSeconds(226), false));
        recoveryPolicy.RecordRuntimeMissing();
        Assert.False(recoveryPolicy.CanAttemptRecovery(rNow.AddHours(1), false));
        Assert.False(recoveryPolicy.CanAttemptRecovery(rNow.AddHours(1), true));

        string stagingRoot = ws.SubPath("staging-cleanup");
        string staleDir = Path.Combine(stagingRoot, "stale");
        string freshDir = Path.Combine(stagingRoot, "fresh");
        string childFreshDir = Path.Combine(stagingRoot, "child-fresh");
        string activeDir = Path.Combine(stagingRoot, "active");
        Directory.CreateDirectory(Path.Combine(staleDir, "nested"));
        File.WriteAllText(Path.Combine(staleDir, "nested", "old.dll"), "old");
        Directory.CreateDirectory(freshDir);
        File.WriteAllText(Path.Combine(freshDir, "new.exe"), "new");
        Directory.CreateDirectory(childFreshDir);
        File.WriteAllText(Path.Combine(childFreshDir, "ticket.json"), "active-write");
        Directory.CreateDirectory(activeDir);
        File.WriteAllText(Path.Combine(activeDir, "CopilotPulse.exe"), "running");

        var cleanupNow = new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
        DateTime staleTime = cleanupNow.AddHours(-25).UtcDateTime;
        DateTime freshTime = cleanupNow.AddHours(-2).UtcDateTime;
        File.SetLastWriteTimeUtc(Path.Combine(staleDir, "nested", "old.dll"), staleTime);
        Directory.SetLastWriteTimeUtc(Path.Combine(staleDir, "nested"), staleTime);
        Directory.SetLastWriteTimeUtc(staleDir, staleTime);
        File.SetLastWriteTimeUtc(Path.Combine(freshDir, "new.exe"), freshTime);
        Directory.SetLastWriteTimeUtc(freshDir, freshTime);
        File.SetLastWriteTimeUtc(Path.Combine(childFreshDir, "ticket.json"), freshTime);
        Directory.SetLastWriteTimeUtc(childFreshDir, staleTime);
        File.SetLastWriteTimeUtc(Path.Combine(activeDir, "CopilotPulse.exe"), staleTime);
        Directory.SetLastWriteTimeUtc(activeDir, staleTime);

        int cleaned = UpdatePolicy.CleanupStaleStaging(stagingRoot, TimeSpan.FromHours(24), cleanupNow, activeDir);
        Assert.Equal(1, cleaned);
        Assert.False(Directory.Exists(staleDir));
        Assert.True(Directory.Exists(freshDir));
        Assert.True(Directory.Exists(childFreshDir));
        Assert.True(Directory.Exists(activeDir));

        foreach (string dir in new[] { "history", "WebView2", "migration-backups", "sampling", "archives", "skins" })
            Assert.True(UpdatePolicy.ShouldExcludeFromRuntimeCopy(dir, isDirectory: true));
        Assert.False(UpdatePolicy.ShouldExcludeFromRuntimeCopy("en", isDirectory: true));

        foreach (string file in new[] { "preferences.json", "consumption.json", "connection.json", "instance.lock", "tasks.json", "reminders.json", "update-state.json", "migration.json", "smoke-result.json", "errors.log", "2026-10.jsonl", "foo.tmp", "app.lock" })
            Assert.True(UpdatePolicy.ShouldExcludeFromRuntimeCopy(file, isDirectory: false));
        Assert.False(UpdatePolicy.ShouldExcludeFromRuntimeCopy("CopilotPulse.dll", isDirectory: false));
        Assert.False(UpdatePolicy.ShouldExcludeFromRuntimeCopy("CopilotPulse.resources.dll", isDirectory: false));
    }

    [Fact]
    public async Task ZipReleasePreferenceFallbackVerificationAndZipSlipProtection()
    {
        var nextVersion = new Version(UpdatePolicy.Current.Major, UpdatePolicy.Current.Minor + 1, 0);
        string nextStr = nextVersion.ToString();
        string repo = "andylu1988/copilot-pulse";

        string mixedJson = JsonSerializer.Serialize(new
        {
            draft = false,
            prerelease = false,
            tag_name = "v" + nextStr,
            assets = new[]
            {
                new { name = $"CopilotPulse-Setup-{nextStr}-x64.exe", browser_download_url = $"https://github.com/{repo}/releases/download/v{nextStr}/CopilotPulse-Setup-{nextStr}-x64.exe", digest = ValidDigest, size = 2048 },
                new { name = $"CopilotPulse-{nextStr}-x64.zip", browser_download_url = $"https://github.com/{repo}/releases/download/v{nextStr}/CopilotPulse-{nextStr}-x64.zip", digest = ValidDigest, size = 2048 },
                new { name = $"CopilotPulse-{nextStr}-x86.zip", browser_download_url = $"https://github.com/{repo}/releases/download/v{nextStr}/CopilotPulse-{nextStr}-x86.zip", digest = ValidDigest, size = 2048 },
                new { name = $"CopilotPulse-Setup-{nextStr}-arm64.exe", browser_download_url = $"https://github.com/{repo}/releases/download/v{nextStr}/CopilotPulse-Setup-{nextStr}-arm64.exe", digest = ValidDigest, size = 2048 }
            }
        });

        // Prefers .zip when both .zip and .exe exist
        Assert.Equal($"CopilotPulse-{nextStr}-x64.zip", UpdatePolicy.Parse(mixedJson, repo, UpdatePolicy.Current, Architecture.X64, Architecture.X64)?.AssetName);
        Assert.Equal($"CopilotPulse-{nextStr}-x86.zip", UpdatePolicy.Parse(mixedJson, repo, UpdatePolicy.Current, Architecture.X86, Architecture.X86)?.AssetName);
        // Falls back to .exe when .zip for that architecture is absent
        Assert.Equal($"CopilotPulse-Setup-{nextStr}-arm64.exe", UpdatePolicy.Parse(mixedJson, repo, UpdatePolicy.Current, Architecture.Arm64, Architecture.Arm64)?.AssetName);

        // VerifyAsync accepts valid .zip SHA-256 and rejects mismatch
        string validZip = ws.SubPath("valid-package.zip");
        using (var archive = ZipFile.Open(validZip, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("sub/hello.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("ok");
        }
        string zipHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(validZip)));
        await UpdatePolicy.VerifyAsync(validZip, zipHash, verifyAuthenticode: true);
        await Assert.ThrowsAsync<InvalidDataException>(() => UpdatePolicy.VerifyAsync(validZip, new string('0', 64), verifyAuthenticode: true));

        string extractOut = ws.SubPath("extracted-ok");
        UpdatePolicy.ExtractZipSafely(validZip, extractOut);
        Assert.Equal("ok", File.ReadAllText(Path.Combine(extractOut, "sub", "hello.txt")));

        // Zip-slip path traversal must be rejected
        string evilZip = ws.SubPath("evil-traversal.zip");
        using (var archive = ZipFile.Open(evilZip, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("../escape.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("bad");
        }
        await Assert.ThrowsAsync<InvalidDataException>(() => Task.Run(() => UpdatePolicy.ExtractZipSafely(evilZip, ws.SubPath("extracted-evil"))));
    }

    [Fact]
    public void ScheduledSkinDailyRecapAndTerminalSnippetsWork()
    {
        var prefs = new Preferences
        {
            AutoSkinByTime = true,
            DaySkinId = "eink",
            NightSkinId = "matrix",
            DayStartHour = 8,
            NightStartHour = 19,
            DailyRecapEnabled = true,
            DailyRecapHour = 18,
            DailyRecapMinute = 30,
            DigestEquivalentUnit = "invalid"
        };
        SettingsPolicy.Normalize(prefs);
        Assert.Equal("latte", prefs.DigestEquivalentUnit);
        Assert.Equal("eink", SettingsPolicy.ResolveScheduledSkin(prefs, new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero)));
        Assert.Equal("matrix", SettingsPolicy.ResolveScheduledSkin(prefs, new DateTimeOffset(2026, 12, 18, 22, 0, 0, TimeSpan.Zero)));

        var state = new ReminderState();
        var warnings = new UsageWarnings();
        var now = new DateTimeOffset(2026, 12, 18, 18, 45, 0, TimeSpan.Zero);
        var data = new Consumption { Ok = true, Total = 100m, FetchedAt = now };
        var recap = ReminderCoordinator.Evaluate(
            new ReminderEvaluationInput(data, "", now, now, false, TimeZoneInfo.Utc, null, 12.50m, 14, 75m),
            state,
            prefs,
            warnings);
        Assert.Single(recap.Notifications);
        Assert.Contains("$12.50", recap.Notifications[0].Body);
        Assert.Contains("14:00", recap.Notifications[0].Body);

        Assert.Contains("Get-CopilotPulsePrompt", IntegrationService.TerminalSnippet("powershell", @"C:\data\status-summary.json"));
        Assert.Contains("powerline", IntegrationService.TerminalSnippet("ohmyposh", @"C:\data\status-summary.json"));
        Assert.Contains("[custom.copilot_pulse]", IntegrationService.TerminalSnippet("starship", @"C:\data\status-summary.json"));

        var islandPrefs = new Preferences { IslandHoverDelayMs = 9999 };
        SettingsPolicy.Normalize(islandPrefs);
        Assert.Equal(2000, islandPrefs.IslandHoverDelayMs);
        Assert.True(islandPrefs.IslandClickToExpand);
        islandPrefs.IslandHoverDelayMs = 1000;
        SettingsPolicy.Normalize(islandPrefs);
        Assert.Equal(1000, islandPrefs.IslandHoverDelayMs);

        foreach (string mode in new[] { "mini", "island", "compact", "full" })
            foreach (string tbMode in new[] { "auto", "always", "off" })
                Assert.True(SettingsPolicy.ShouldShowInTaskbar(mode, tbMode, false));

        Assert.False(SettingsPolicy.ShouldShowInTaskbar("mini", "auto", true));
        Assert.False(SettingsPolicy.ShouldShowInTaskbar("island", "auto", true));
        Assert.True(SettingsPolicy.ShouldShowInTaskbar("compact", "auto", true));
        Assert.True(SettingsPolicy.ShouldShowInTaskbar("full", "auto", true));
        Assert.True(SettingsPolicy.ShouldShowInTaskbar("mini", "always", true));
        Assert.True(SettingsPolicy.ShouldShowInTaskbar("island", "always", true));
        Assert.False(SettingsPolicy.ShouldShowInTaskbar("compact", "off", true));
        Assert.False(SettingsPolicy.ShouldShowInTaskbar("mini", "off", true));

        var renderFailure = new System.Runtime.InteropServices.COMException("UCEERR_RENDERTHREADFAILURE", ErrorLogPolicy.RenderThreadFailureHResult);
        Assert.True(ErrorLogPolicy.IsRenderThreadFailure(renderFailure));
        Assert.True(ErrorLogPolicy.IsRenderThreadFailure(new InvalidOperationException("wrapped", renderFailure)));
        Assert.False(ErrorLogPolicy.IsRenderThreadFailure(new InvalidOperationException("normal")));
        Assert.False(ErrorLogPolicy.IsRenderThreadFailure(null));

        Assert.False(SettingsPolicy.ShouldOpenIslandDrawerAbove(6, 48, 320, 0, 1040));
        Assert.True(SettingsPolicy.ShouldOpenIslandDrawerAbove(980, 48, 320, 0, 1040));
        Assert.False(SettingsPolicy.ShouldOpenIslandDrawerAbove(400, 48, 320, 0, 1040));
        Assert.True(SettingsPolicy.ShouldOpenIslandDrawerAbove(-60, 48, 320, -1080, 0));
    }
}
