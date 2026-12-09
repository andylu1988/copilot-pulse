using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace CopilotPulse.Tests;

public sealed class WindowViewModelTests : IDisposable
{
    private readonly TestWorkspace ws = new();

    public void Dispose() => ws.Dispose();

    [Fact]
    public async Task AboutViewModelHandlesDemoCloudVersionsErrorsAndEnglishLabels()
    {
        var prefs = new Preferences { UpdateRepository = "andylu1988/copilot-pulse" };

        var demoVm = new AboutViewModel(
            prefs,
            (_, _) => throw new InvalidOperationException("Demo should not call network"),
            isDemoOrSmoke: () => true,
            isEnglish: () => false);
        Assert.Equal("当前本地版本", demoVm.LocalVersionLabel);
        await demoVm.CheckLatestAsync(CancellationToken.None);
        Assert.Equal(UpdatePolicy.Current.ToString(), demoVm.CloudVersion);
        Assert.Contains("（演示数据）", demoVm.Status);

        var newer = new Version(UpdatePolicy.Current.Major + 1, 0, 0);
        var enVm = new AboutViewModel(
            prefs,
            (_, _) => Task.FromResult<Version?>(newer),
            isDemoOrSmoke: () => false,
            isEnglish: () => true);
        Assert.Equal("Local version", enVm.LocalVersionLabel);
        await enVm.CheckLatestAsync(CancellationToken.None);
        Assert.Equal(newer.ToString(), enVm.CloudVersion);
        Assert.Contains("new version", enVm.Status, StringComparison.OrdinalIgnoreCase);

        var nullVm = new AboutViewModel(prefs, (_, _) => Task.FromResult<Version?>(null), isEnglish: () => false);
        await nullVm.CheckLatestAsync(CancellationToken.None);
        Assert.Equal("没有可用的正式安装包", nullVm.CloudVersion);

        var errVm = new AboutViewModel(prefs, (_, _) => Task.FromException<Version?>(new IOException("offline")), isEnglish: () => false);
        await errVm.CheckLatestAsync(CancellationToken.None);
        Assert.Equal("暂时无法检查", errVm.CloudVersion);
        Assert.True(errVm.IsRefreshEnabled);

        var pendingTcs = new TaskCompletionSource<Version?>();
        int checkCalls = 0;
        var coalescedVm = new AboutViewModel(prefs, (_, _) => { checkCalls++; return pendingTcs.Task; }, isEnglish: () => false);
        var firstCheck = coalescedVm.CheckLatestAsync(CancellationToken.None);
        var duplicateCheck = coalescedVm.CheckLatestAsync(CancellationToken.None);
        Assert.Equal(1, checkCalls);
        Assert.Same(firstCheck, duplicateCheck);
        Assert.False(duplicateCheck.IsCompleted);
        pendingTcs.SetResult(newer);
        await Task.WhenAll(firstCheck, duplicateCheck);
        Assert.Equal(newer.ToString(), coalescedVm.CloudVersion);
    }

    [Fact]
    public async Task DiagnosticsViewModelPopulatesChecksSerializesAndHandlesBusyAndErrors()
    {
        var tcs = new TaskCompletionSource<DiagnosticReport>();
        int calls = 0;
        var vm = new DiagnosticsViewModel(() =>
        {
            calls++;
            return tcs.Task;
        }, isEnglish: () => false);

        var first = vm.ReloadAsync();
        var duplicateWhileBusy = vm.ReloadAsync();
        Assert.Equal(1, calls);
        Assert.Same(first, duplicateWhileBusy);
        Assert.False(duplicateWhileBusy.IsCompleted);

        tcs.SetResult(new DiagnosticReport(
            DateTimeOffset.UtcNow,
            "1.15.1",
            "UTC",
            false,
            new[] { new DiagnosticCheck("浏览器会话", "OK", "就绪") }));
        await Task.WhenAll(first, duplicateWhileBusy);

        Assert.True(vm.HasReport);
        Assert.False(vm.HasStatusMessage);
        var item = Assert.Single(vm.Checks);
        Assert.Equal("OK · 浏览器会话", item.Header);
        Assert.Equal("OK · 浏览器会话\n就绪", item.DisplayText);
        var serialized = JsonSerializer.Deserialize<DiagnosticReport>(vm.SerializeReport(), Store.Json)!;
        Assert.Equal("浏览器会话", serialized.Checks[0].Name);

        var errorVm = new DiagnosticsViewModel(() => Task.FromException<DiagnosticReport>(new IOException("disk")), isEnglish: () => true);
        await errorVm.ReloadAsync();
        Assert.False(errorVm.HasReport);
        Assert.True(errorVm.HasStatusMessage);
        Assert.Empty(errorVm.Checks);
        Assert.Contains("Diagnostics unavailable", errorVm.StatusMessage);
    }

    [Fact]
    public async Task UpdateViewModelRunsOneClickFlowHandlesFailuresAndSwitchesRepository()
    {
        var prefs = new Preferences { UpdateRepository = "andylu1988/copilot-pulse" };
        var events = new List<string>();
        string downloadedFile = ws.SubPath("installer.exe");
        var candidate = new UpdateRelease(new Version(9, 0, 0), "v9.0.0", "andylu1988/copilot-pulse", "CopilotPulse-Setup-9.0.0-x64.exe", "https://example.invalid/setup.exe", new string('a', 64));

        var actions = new UpdateActions(
            (_, _) => { events.Add("check"); return Task.FromResult<UpdateRelease?>(candidate); },
            (_, _) => { events.Add("download"); File.WriteAllText(downloadedFile, "bin"); return Task.FromResult(downloadedFile); },
            (_, _) => { events.Add("install"); return Task.CompletedTask; },
            () => events.Add("restart"));

        int persisted = 0;
        var vm = new UpdateViewModel(prefs, candidate, null, actions, _ => persisted++, isEnglish: () => false);
        Assert.Contains("9.0.0", vm.Status);
        Assert.Equal("一键更新并重启", vm.InstallButtonText);

        await vm.UpdateAsync(CancellationToken.None);
        Assert.Equal(new[] { "check", "download", "install", "restart" }, events);

        events.Clear();
        var latestActions = actions with { Check = (_, _) => Task.FromResult<UpdateRelease?>(null) };
        var latestVm = new UpdateViewModel(prefs, null, null, latestActions, isEnglish: () => false);
        await latestVm.UpdateAsync(CancellationToken.None);
        Assert.Empty(events);
        Assert.Contains("无需更新", latestVm.Status);

        var failActions = actions with { Download = (_, _) => Task.FromException<string>(new IOException("network")) };
        var failVm = new UpdateViewModel(prefs, null, null, failActions, _ => persisted++, isEnglish: () => false);
        await failVm.UpdateAsync(CancellationToken.None);
        Assert.True(failVm.IsInteractive);
        Assert.Contains("当前版本未修改", failVm.Status);

        failVm.SelectedRepository = "andylu_microsoft/copilot-pulse";
        Assert.Equal(1, persisted);
        Assert.Equal("andylu_microsoft/copilot-pulse", prefs.UpdateRepository);
        Assert.Equal("请选择检查更新。", failVm.Status);

        await failVm.CheckAsync(CancellationToken.None);
        Assert.Contains("9.0.0", failVm.Status);
    }
}
