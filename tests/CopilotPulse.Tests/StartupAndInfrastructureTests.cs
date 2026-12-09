using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using Xunit;

namespace CopilotPulse.Tests;

public sealed class StartupAndInfrastructureTests : IDisposable
{
    private readonly TestWorkspace ws = new();

    public void Dispose() => ws.Dispose();

    [Fact]
    public void StartupOptionsGatesDevReviewHarnessAndPreservesProductionFlags()
    {
        string defaultDir = ws.SubPath("default-data");
        string reviewDir = ws.SubPath("review-out");
        string installer = ws.SubPath("setup.exe");
        string capture = ws.SubPath("snap.png");
        string ssoDir = ws.SubPath("sso");

        var devFlags = new[]
        {
            "--review-appearance", reviewDir,
            "--review-performance", reviewDir,
            "--review-workspace", reviewDir,
            "--review-tasks", reviewDir,
            "--review-settings", reviewDir,
            "--review-mini", reviewDir,
            "--review-skins", reviewDir,
            "--review-menus", reviewDir,
            "--review-history", reviewDir
        };

        var releaseOptions = StartupOptions.Parse(devFlags, enableReviewHarness: false, isArm64Process: false, null, null, defaultDir);
        Assert.False(releaseOptions.Demo);
        Assert.False(releaseOptions.IsReviewSession);
        Assert.Null(releaseOptions.ActiveReviewDirectory);
        Assert.False(releaseOptions.PerformanceReview);
        Assert.Null(releaseOptions.AppearanceReviewPath);
        Assert.Null(releaseOptions.WorkspaceReviewPath);
        Assert.Null(releaseOptions.TasksReviewPath);
        Assert.Null(releaseOptions.SettingsReviewPath);
        Assert.Null(releaseOptions.MiniReviewPath);
        Assert.Null(releaseOptions.SkinReviewPath);
        Assert.Null(releaseOptions.MenuReviewPath);
        Assert.Null(releaseOptions.HistoryReviewPath);

        var debugOptions = StartupOptions.Parse(devFlags, enableReviewHarness: true, isArm64Process: false, null, null, defaultDir);
        Assert.True(debugOptions.Demo);
        Assert.True(debugOptions.IsReviewSession);
        Assert.True(debugOptions.PerformanceReview);
        Assert.Equal(Path.GetFullPath(reviewDir), debugOptions.AppearanceReviewPath);
        Assert.Equal(Path.GetFullPath(reviewDir), debugOptions.WorkspaceReviewPath);
        Assert.Equal(Path.GetFullPath(reviewDir), debugOptions.TasksReviewPath);
        Assert.Equal(Path.GetFullPath(reviewDir), debugOptions.SettingsReviewPath);
        Assert.Equal(Path.GetFullPath(reviewDir), debugOptions.MiniReviewPath);
        Assert.Equal(Path.GetFullPath(reviewDir), debugOptions.SkinReviewPath);
        Assert.Equal(Path.GetFullPath(reviewDir), debugOptions.MenuReviewPath);
        Assert.Equal(Path.GetFullPath(reviewDir), debugOptions.HistoryReviewPath);

        var installerVerify = StartupOptions.Parse(
            new[] { "--review-update", installer, "--capture", capture },
            enableReviewHarness: false, isArm64Process: false, null, null, defaultDir);
        Assert.True(installerVerify.Demo);
        Assert.True(installerVerify.IsolatedInstance);
        Assert.False(installerVerify.IsReviewSession);
        Assert.Equal(Path.GetFullPath(installer), installerVerify.UpdateReviewInstaller);
        Assert.Equal(Path.GetFullPath(capture), installerVerify.CapturePath);

        var ssoOpts = StartupOptions.Parse(
            new[] { "--sso-check", ssoDir, "--login", "--history", "--skins", "--mini", "--skin", "matrix" },
            enableReviewHarness: false, isArm64Process: false, null, null, defaultDir);
        Assert.True(ssoOpts.SsoCheck);
        Assert.True(ssoOpts.Smoke);
        Assert.True(ssoOpts.IsolatedInstance);
        Assert.True(ssoOpts.OpenLogin);
        Assert.True(ssoOpts.HistoryAtStartup);
        Assert.True(ssoOpts.SkinsAtStartup);
        Assert.True(ssoOpts.MiniAtStartup);
        Assert.Equal("matrix", ssoOpts.StartSkin);
        Assert.Equal(Path.GetFullPath(ssoDir), ssoOpts.DataDirectory);

        Assert.True(StartupOptions.Parse(Array.Empty<string>(), false, isArm64Process: true, allowHardwareRenderingEnv: null, null, defaultDir).ForceSoftwareRendering);
        Assert.False(StartupOptions.Parse(Array.Empty<string>(), false, isArm64Process: true, allowHardwareRenderingEnv: "1", null, defaultDir).ForceSoftwareRendering);
        Assert.True(StartupOptions.Parse(new[] { "--review-software" }, false, isArm64Process: false, null, null, defaultDir).ForceSoftwareRendering);

        var applyWithTicket = StartupOptions.Parse(new[] { "--apply-update", installer }, false, false, null, null, defaultDir);
        Assert.True(applyWithTicket.ApplyUpdateRequested);
        Assert.Equal(installer, applyWithTicket.ApplyUpdateTicketPath);

        var applyBare = StartupOptions.Parse(new[] { "--apply-update" }, false, false, null, null, defaultDir);
        Assert.True(applyBare.ApplyUpdateRequested);
        Assert.Null(applyBare.ApplyUpdateTicketPath);

        Assert.True(StartupOptions.Parse(Array.Empty<string>(), false, false, null, allowMultipleEnv: "1", defaultDir).IsolatedInstance);
    }

    [Fact]
    public async Task StoreWriteToIsAtomicUnderConcurrency()
    {
        string dir = ws.SubPath("store");
        Store.WriteTo(dir, "prefs.json", new Preferences { Language = "en", RefreshSeconds = 120 });
        var loaded = Store.ReadFrom<Preferences>(dir, "prefs.json");
        Assert.NotNull(loaded);
        Assert.Equal("en", loaded.Language);
        Assert.Equal(120, loaded.RefreshSeconds);

        var tasks = Enumerable.Range(0, 12).Select(i => Task.Run(() =>
        {
            for (int iter = 0; iter < 5; iter++)
            {
                Store.WriteTo(dir, "concurrent.json", new Preferences { RefreshSeconds = 60, AnimationFps = (i % 2 == 0) ? 20 : 30 });
            }
        }));
        await Task.WhenAll(tasks);

        var finalPrefs = Store.ReadFrom<Preferences>(dir, "concurrent.json");
        Assert.NotNull(finalPrefs);
        Assert.True(finalPrefs.AnimationFps is 20 or 30);
        Assert.Empty(Directory.GetFiles(dir, "*.tmp"));

        File.WriteAllText(Path.Combine(dir, "broken.json"), "{invalid");
        Assert.Null(Store.ReadFrom<Preferences>(dir, "broken.json"));
        Assert.Null(Store.ReadFrom<Preferences>(dir, "missing.json"));
    }

    [Fact]
    public void ErrorLogPolicyRedactsExceptionMessageAndAppendsSafely()
    {
        Exception ex;
        try
        {
            throw new InvalidOperationException("https://secret-auth.example/callback?code=TOPSECRET&login=alice@corp.test");
        }
        catch (Exception captured)
        {
            ex = captured;
        }

        string formatted = ErrorLogPolicy.Format("dispatcher", ex, new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
        Assert.Contains("[dispatcher]", formatted);
        Assert.Contains("InvalidOperationException", formatted);
        Assert.DoesNotContain("TOPSECRET", formatted);
        Assert.DoesNotContain("alice@corp.test", formatted);

        string logDir = ws.SubPath("logs");
        Assert.True(ErrorLogPolicy.TryAppend(logDir, "startup", ex));
        string written = File.ReadAllText(Path.Combine(logDir, "errors.log"));
        Assert.Contains("[startup]", written);
        Assert.DoesNotContain("TOPSECRET", written);

        string blockedFile = ws.SubPath("not-a-folder");
        File.WriteAllText(blockedFile, "x");
        Assert.False(ErrorLogPolicy.TryAppend(blockedFile, "task", ex));
    }

    [Fact]
    public void LocalizationResxParityAndResourceManagerLookup()
    {
        string repoRoot = TestWorkspace.FindRepoRoot();
        var zhDoc = XDocument.Load(Path.Combine(repoRoot, "Resources/UiStrings.resx"));
        var enDoc = XDocument.Load(Path.Combine(repoRoot, "Resources/UiStrings.en.resx"));

        Dictionary<string, string> ReadResx(XDocument doc)
        {
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var data in doc.Root!.Elements("data"))
            {
                string key = (string)data.Attribute("name")!;
                string val = data.Element("value")!.Value;
                Assert.False(string.IsNullOrWhiteSpace(key));
                Assert.False(string.IsNullOrEmpty(val));
                Assert.True(dict.TryAdd(key, val), $"Duplicate resource key: {key}");
            }
            return dict;
        }

        var zhEntries = ReadResx(zhDoc);
        var enEntries = ReadResx(enDoc);
        Assert.Equal(zhEntries.Keys.OrderBy(k => k), enEntries.Keys.OrderBy(k => k));

        var zhToEn = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string key in zhEntries.Keys)
        {
            string zh = zhEntries[key];
            string en = enEntries[key];
            if (zhToEn.TryGetValue(zh, out string? existingEn))
                Assert.Equal(existingEn, en);
            else
                zhToEn[zh] = en;
        }

        Assert.Equal("Copilot Pulse 已在运行。请从系统托盘打开。", UiText.Get("App_AlreadyRunning", english: false));
        Assert.Equal("Copilot Pulse is already running. Open it from the system tray.", UiText.Get("App_AlreadyRunning", english: true));
        Assert.Equal("组件遇到错误，请重新启动。用量及登录状态保留在本机。", UiText.Get("App_ComponentError", english: false));
        Assert.Equal("A component encountered an error. Please restart. Usage history and sign-in state remain on this PC.", UiText.Get("App_ComponentError", english: true));

        Assert.True(UiText.CatalogEntries.Count >= 220);
        Assert.Equal("Preferences…", UiText.Translate("设置…", english: true));
        Assert.Equal("设置…", UiText.Translate("设置…", english: false));
        Assert.Equal("Month net change —", UiText.Translate("本月净增长 —", english: true));
        Assert.Equal("Used 42%", UiText.Translate("已使用 42%", english: true));
        Assert.Equal("Recorded 12 samples", UiText.Translate("实际记录 12 次", english: true));
    }
}
