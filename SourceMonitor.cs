using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace CopilotPulse;

public sealed class SourceMonitor : IDisposable
{
    public const string Target = "https://copilot.github.microsoft.com/?section=limits&tab=consumption";
    private readonly Window window;
    private WebView2 web;
    private readonly string script;
    private readonly SemaphoreSlim browserGate = new(1, 1);
    private readonly WebViewRecoveryPolicy recovery = new();
    private CancellationTokenSource browserLifetime = new();
    private const string ParkedUri = "about:blank";
    private bool ready, busy, disposed, needsRecreate, windowsAccountHintApplied, parkedIdle, parking, windowRequested, coldSleeping;
    private bool lastSourceVerified, canParkIdle;
    private int parkingGeneration;
    private Task? parkingTask;
    private string lastSourceHost = "", lastExtractionReason = "";
    public bool ColdSleepEnabled { get; set; }
    public bool IsVisible => window.IsVisible;
    public event Action<Consumption>? Received;
    public event Action<string>? Status;

    public SourceMonitor()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("CopilotPulse.extract-consumption.js")!;
        using var reader = new StreamReader(stream);
        script = reader.ReadToEnd();
        web = new WebView2();
        window = new Window
        {
            Title = "Copilot Pulse · Microsoft 登录与数据源", Width = 1120, Height = 820,
            Icon = BrandIcon.Window, Content = web, Background = Brushes.White, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ShowInTaskbar = false, ShowActivated = false, Opacity = 0
        };
        window.Closing += KeepWindow;
    }

    private CancellationToken ResetBrowserLifetime()
    {
        var previous = browserLifetime;
        var next = new CancellationTokenSource();
        browserLifetime = next;
        try { previous.Cancel(); } catch (ObjectDisposedException) { }
        return next.Token;
    }

    private void CancelBrowserLifetime()
    {
        try { browserLifetime.Cancel(); } catch (ObjectDisposedException) { }
    }

    private void RecreateWebViewControl()
    {
        window.Content = null;
        try { web.Dispose(); } catch (Exception) { }
        web = new WebView2();
        window.Content = web;
        needsRecreate = false;
    }

    private CoreWebView2? TryGetCoreWebView2()
    {
        try { return web.CoreWebView2; }
        catch (Exception)
        {
            ready = false;
            needsRecreate = true;
            return null;
        }
    }

    private void SetMemoryTarget(bool low)
    {
        var core = TryGetCoreWebView2();
        if (!ready || disposed || core == null) return;
        try
        {
            core.MemoryUsageTargetLevel = low
                ? CoreWebView2MemoryUsageTargetLevel.Low
                : CoreWebView2MemoryUsageTargetLevel.Normal;
        }
        catch (Exception) { }
    }
    private void KeepWindow(object? sender, CancelEventArgs e)
    {
        if (disposed) return;
        e.Cancel = true;
        window.Hide();
        windowRequested = false;
        SetMemoryTarget(true);
        _ = ParkIdleAsync();
    }
    private static bool IsSource(Uri? uri) => uri?.Scheme == "https" && uri.Host == "copilot.github.microsoft.com";
    private static bool IsParked(string? uri) => string.Equals(uri, ParkedUri, StringComparison.OrdinalIgnoreCase);
    private static bool IsParked(Uri? uri) => IsParked(uri?.OriginalString);

    private void AttachCoreHandlers(CoreWebView2 core)
    {
        core.ProcessFailed += (sender, args) =>
        {
            if (!ReferenceEquals(sender, web.CoreWebView2) || disposed) return;
            App.TraceStartup($"webview process failed {args.ProcessFailedKind} exit 0x{args.ExitCode:X8}");
            if (args.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
            {
                ready = false;
                needsRecreate = true;
                parkedIdle = false;
                parking = false;
                canParkIdle = false;
                parkingGeneration++;
                CancelBrowserLifetime();
                bool exhausted = recovery.RecordProcessFailure(DateTimeOffset.UtcNow);
                Status?.Invoke(exhausted ? "runtime" : "network");
            }
            else
            {
                canParkIdle = false;
                parkedIdle = false;
                Status?.Invoke("network");
            }
        };
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Profile.IsPasswordAutosaveEnabled = false;
        core.Profile.IsGeneralAutofillEnabled = false;
        core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        core.DownloadStarting += (_, e) => e.Cancel = true;
        core.NavigationStarting += (sender, e) =>
        {
            if (!ReferenceEquals(sender, web.CoreWebView2) || disposed) { e.Cancel = true; return; }
            if (IsParked(e.Uri)) return;
            if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) || uri.Scheme != "https") { e.Cancel = true; return; }
            var hinted = WindowsSso.HintForCopilotAuthorization(e.Uri);
            if (hinted != null) { windowsAccountHintApplied = true; e.Cancel = true; core.Navigate(hinted); }
        };
        core.NewWindowRequested += (sender, e) =>
        {
            e.Handled = true;
            if (!ReferenceEquals(sender, web.CoreWebView2) || disposed) return;
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) && uri.Scheme == "https") core.Navigate(e.Uri);
        };
        core.NavigationCompleted += async (sender, e) =>
        {
            if (!ReferenceEquals(sender, web.CoreWebView2) || disposed) return;
            App.TraceStartup($"webview navigation completed success={e.IsSuccess} error={e.WebErrorStatus}");
            if (busy || !e.IsSuccess || !IsSource(web.Source)) return;
            // After interactive sign-in, return to the requested consumption tab.
            if (web.Source?.Query.Contains("tab=consumption") != true) { core.Navigate(Target); return; }
            await ReadCurrentAsync();
        };
    }

    private async Task<bool> EnsureInitializedLockedAsync(bool manual)
    {
        if (disposed) return false;
        if (ready && TryGetCoreWebView2() != null) return true;
        if (!recovery.CanAttemptRecovery(DateTimeOffset.UtcNow, manual)) return false;
        if (manual) recovery.ResetForManualRetry();
        if (needsRecreate) RecreateWebViewControl();
        bool revealedForInit = false;
        try
        {
            if (!window.IsVisible)
            {
                if (!windowRequested)
                {
                    window.Opacity = 0;
                    window.ShowInTaskbar = false;
                    window.ShowActivated = false;
                }
                window.Show();
                revealedForInit = true;
            }
            ResetBrowserLifetime();
            var options = new CoreWebView2EnvironmentOptions
            {
                AllowSingleSignOnUsingOSPrimaryAccount = true,
                AdditionalBrowserArguments = "--disable-features=BackForwardCache,Translate,OptimizationHints,MediaRouter --renderer-process-limit=1 --disk-cache-size=16777216 --media-cache-size=1048576"
            };
            var env = await CoreWebView2Environment.CreateAsync(null, App.WebViewDirectory, options);
            await web.EnsureCoreWebView2Async(env);
            if (disposed || web.CoreWebView2 == null) return false;
            AttachCoreHandlers(web.CoreWebView2);
            ready = true;
            coldSleeping = false;
            needsRecreate = false;
            parkedIdle = false;
            parking = false;
            canParkIdle = false;
            if (!windowRequested && window.IsVisible) window.Hide();
            window.Opacity = 1;
            window.ShowActivated = true;
            return true;
        }
        catch (WebView2RuntimeNotFoundException)
        {
            ready = false;
            needsRecreate = false;
            if (!disposed)
            {
                recovery.RecordRuntimeMissing();
                windowRequested = false;
                window.Hide();
                Status?.Invoke("runtime");
            }
            return false;
        }
        catch (Exception)
        {
            ready = false;
            needsRecreate = true;
            if (!disposed)
            {
                if (revealedForInit && !windowRequested) window.Hide();
                bool exhausted = recovery.RecordProcessFailure(DateTimeOffset.UtcNow);
                Status?.Invoke(exhausted ? "runtime" : "network");
            }
            return false;
        }
    }

    public async Task InitializeAsync(bool showWhenReady = false)
    {
        if (disposed) return;
        if (showWhenReady)
        {
            windowRequested = true;
            window.Opacity = 1;
            window.ShowInTaskbar = true;
            window.ShowActivated = true;
            window.Show();
            window.Activate();
        }
        try
        {
            await browserGate.WaitAsync();
            try
            {
                if (disposed) return;
                if (!await EnsureInitializedLockedAsync(manual: true)) return;
                await RefreshCoreAsync();
            }
            finally { browserGate.Release(); }
            if (!disposed && !window.IsVisible) { SetMemoryTarget(true); await ParkIdleAsync(); }
        }
        catch (OperationCanceledException) when (disposed) { }
        catch (Exception ex)
        {
            ready = false;
            needsRecreate = true;
            ErrorLogPolicy.TryAppend(App.DataDirectory, "monitor", ex);
            if (!disposed) Status?.Invoke("network");
        }
    }

    public async Task RefreshAsync(bool manual = false)
    {
        if (disposed) return;
        try
        {
            await browserGate.WaitAsync();
            try
            {
                if (disposed) return;
                if (!ready || TryGetCoreWebView2() == null)
                {
                    if (!await EnsureInitializedLockedAsync(manual)) return;
                }
                await RefreshCoreAsync();
            }
            finally { browserGate.Release(); }
            if (!disposed && !window.IsVisible) { SetMemoryTarget(true); await ParkIdleAsync(); }
        }
        catch (OperationCanceledException) when (disposed) { }
        catch (Exception ex)
        {
            ready = false;
            needsRecreate = true;
            ErrorLogPolicy.TryAppend(App.DataDirectory, "monitor", ex);
            if (!disposed) Status?.Invoke("network");
        }
    }

    private async Task RefreshCoreAsync()
    {
        if (!await WakeForNavigationAsync()) return;
        var core = TryGetCoreWebView2();
        if (core == null) return;
        var ct = browserLifetime.Token;
        busy = true;
        Status?.Invoke("syncing");
        try
        {
            if (window.IsVisible && !IsSource(web.Source))
            {
                if (web.Source == null || IsParked(web.Source)) core.Navigate(Target);
                else Status?.Invoke("login");
                return;
            }
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnCompleted(object? s, CoreWebView2NavigationCompletedEventArgs e)
            {
                if (!ReferenceEquals(s, web.CoreWebView2)) return;
                // Adding the OS account hint replaces one navigation. Wait for its successor.
                if (e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled) completion.TrySetResult(e.IsSuccess);
            }
            core.NavigationCompleted += OnCompleted;
            using var reg = ct.Register(() => completion.TrySetCanceled(ct));
            try
            {
                core.Navigate(Target);
                var winner = await Task.WhenAny(completion.Task, Task.Delay(TimeSpan.FromSeconds(30), ct));
                if (disposed || ct.IsCancellationRequested) return;
                if (winner != completion.Task || !await completion.Task)
                {
                    if (!disposed && !ct.IsCancellationRequested)
                    {
                        try { core.Stop(); } catch (Exception) { }
                        Status?.Invoke("network");
                    }
                    return;
                }
            }
            finally { core.NavigationCompleted -= OnCompleted; }
            await ExtractAsync(ct);
        }
        catch (OperationCanceledException) when (disposed || ct.IsCancellationRequested) { }
        catch (Exception) { if (!disposed && !ct.IsCancellationRequested) Status?.Invoke("network"); }
        finally
        {
            busy = false;
        }
    }

    private async Task ReadCurrentAsync()
    {
        if (busy || disposed) return;
        await browserGate.WaitAsync();
        bool started = false;
        try
        {
            if (busy || disposed || !ready || web.CoreWebView2 == null) return;
            started = true;
            busy = true;
            Status?.Invoke("syncing");
            var ct = browserLifetime.Token;
            try { await ExtractAsync(ct); }
            catch (OperationCanceledException) when (disposed || ct.IsCancellationRequested) { }
            catch (Exception) { if (!disposed && !ct.IsCancellationRequested) Status?.Invoke("network"); }
        }
        finally
        {
            if (started) busy = false;
            browserGate.Release();
        }
        if (!disposed && !window.IsVisible) { SetMemoryTarget(true); await ParkIdleAsync(); }
    }

    private async Task ExtractAsync(CancellationToken ct)
    {
        canParkIdle = false;
        if (!IsSource(web.Source))
        {
            lastExtractionReason = "login";
            Status?.Invoke("login");
            return;
        }
        int loginHits = 0;
        Consumption? pendingWithoutModels = null;
        int modelWaitTicks = 0;
        for (int i = 0; i < 24 && !disposed && !ct.IsCancellationRequested; i++)
        {
            if (!IsSource(web.Source))
            {
                lastExtractionReason = "login";
                Status?.Invoke("login");
                return;
            }
            string json = await web.ExecuteScriptAsync(script);
            if (disposed || ct.IsCancellationRequested) return;
            var data = JsonSerializer.Deserialize<Consumption>(json, Store.Json);
            if (data?.Ok == true)
            {
                if (data.Models is { Count: > 0 } || modelWaitTicks >= 8)
                {
                    CommitConsumption(data);
                    return;
                }
                pendingWithoutModels = data;
                modelWaitTicks++;
                await Task.Delay(600, ct);
                continue;
            }
            if (pendingWithoutModels != null && !disposed && !ct.IsCancellationRequested)
            {
                CommitConsumption(pendingWithoutModels);
                return;
            }
            lastSourceHost = web.Source?.Host ?? lastSourceHost;
            lastExtractionReason = string.IsNullOrEmpty(data?.Reason) ? "parse-error" : data.Reason;
            if (lastExtractionReason == "login")
            {
                loginHits++;
                if (loginHits >= 3)
                {
                    Status?.Invoke("login");
                    return;
                }
            }
            else loginHits = 0;
            await Task.Delay(600, ct);
        }
        if (pendingWithoutModels != null && !disposed && !ct.IsCancellationRequested)
        {
            CommitConsumption(pendingWithoutModels);
            return;
        }
        if (!disposed && !ct.IsCancellationRequested) Status?.Invoke("layout");
    }

    private void CommitConsumption(Consumption data)
    {
        data.FetchedAt = DateTimeOffset.Now;
        lastSourceVerified = true;
        canParkIdle = true;
        lastSourceHost = web.Source?.Host ?? "copilot.github.microsoft.com";
        lastExtractionReason = "";
        recovery.RecordHealthy();
        Received?.Invoke(data);
        Status?.Invoke("live");
    }

    public async Task<object> GetDiagnosticsAsync()
    {
        try { return await GetDiagnosticsCoreAsync(); }
        catch (InvalidOperationException)
        {
            if (!disposed) Status?.Invoke("runtime");
            return new { initialized = false, runtimeMissing = recovery.RuntimeMissing, recoveryFailures = recovery.ConsecutiveFailures, extractionReason = lastExtractionReason };
        }
    }

    private async Task<object> GetDiagnosticsCoreAsync()
    {
        if (coldSleeping && lastSourceVerified && !window.IsVisible && !disposed)
        {
            var empty = JsonSerializer.Deserialize<JsonElement>("{}");
            return new { initialized = true, windowsPrincipalAvailable = WindowsSso.HasWindowsPrincipal, windowsAccountHintApplied, sourceHost = lastSourceHost, sourcePage = true, parkedIdle = true, coldSleeping = true, prompts = empty, extractionReason = lastExtractionReason, pageShape = empty };
        }
        if (!ready || disposed || web.CoreWebView2 == null)
            return new { initialized = false, runtimeMissing = recovery.RuntimeMissing, recoveryFailures = recovery.ConsecutiveFailures, extractionReason = lastExtractionReason };
        if (lastSourceVerified && !window.IsVisible && (parkedIdle || parking || IsParked(web.Source)))
        {
            var empty = JsonSerializer.Deserialize<JsonElement>("{}");
            return new { initialized = true, windowsPrincipalAvailable = WindowsSso.HasWindowsPrincipal, windowsAccountHintApplied, sourceHost = lastSourceHost, sourcePage = true, parkedIdle, prompts = empty, extractionReason = lastExtractionReason, pageShape = empty };
        }
        string host = web.Source?.Host ?? "";
        bool isSource = IsSource(web.Source);
        // No URLs with query strings, cookies, account names, or token values.
        string prompts = await web.ExecuteScriptAsync("""
            (() => {
              const t = document.body?.innerText || '';
              return {
                emailPrompt: !!document.querySelector('input[type=email]'),
                passwordPrompt: !!document.querySelector('input[type=password]'),
                accountPicker: /pick an account|choose an account|选择帐户|选择账户/i.test(t),
                mfaPrompt: /approve sign in|approve the request|verify your identity|验证你的身份|批准登录/i.test(t),
                errorCode: (t.match(/AADSTS\d+/) || [null])[0],
                requestPrompt: new URL(location.href).searchParams.get('prompt')
              };
            })()
            """);
        string extraction = isSource ? await web.ExecuteScriptAsync(script) : "null";
        string pageShape = isSource ? await web.ExecuteScriptAsync("""
            (() => {
              const lines = (document.body?.innerText || '').split(/\r?\n/).map(s => s.trim()).filter(Boolean);
              // Only fixed UI labels and amounts; exclude account identifiers and authentication data.
              return {
                labels: lines.filter(s => /^(Your month-to-date consumption|Month-to-date consumption by enterprise|Internal USD cost|Monthly limit|[\d,.]+% consumed|\$[\d,.]+(?: internal cost)?$)/i.test(s)).map(s => s.slice(0,160)),
                loginRows: lines.filter(s => /^GitHub login\s/i.test(s)).length,
                standardLimitRows: lines.filter((s,i) => /^Monthly limit/i.test(s) && /^Standard$/i.test(lines[i+1] || '')).length,
                loading: lines.some(s => /^loading[.\u2026]*$/i.test(s)),
                signIn: lines.some(s => /^sign in$/i.test(s))
              };
            })()
            """) : "null";
        var parsedExtraction = JsonSerializer.Deserialize<Consumption>(extraction, Store.Json);
        string reason = parsedExtraction?.Ok == true ? "" : !string.IsNullOrEmpty(parsedExtraction?.Reason) ? parsedExtraction.Reason : lastExtractionReason;
        return new { initialized = true, windowsPrincipalAvailable = WindowsSso.HasWindowsPrincipal, windowsAccountHintApplied, sourceHost = host, sourcePage = isSource, prompts = JsonSerializer.Deserialize<JsonElement>(prompts), extractionReason = reason, pageShape = JsonSerializer.Deserialize<JsonElement>(pageShape) };
    }
    public void ShowLogin()
    {
        if (disposed) return;
        if (recovery.RuntimeMissing)
        {
            MessageBox.Show(UiText.T("无法启动 Microsoft Edge WebView2。请安装或修复 WebView2 Runtime 后重启组件。\nhttps://developer.microsoft.com/microsoft-edge/webview2", "Unable to start Microsoft Edge WebView2. Install or repair the WebView2 Runtime and restart Copilot Pulse.\nhttps://developer.microsoft.com/microsoft-edge/webview2"), "Copilot Pulse");
            return;
        }
        windowRequested = true;
        window.Opacity = 1;
        window.ShowInTaskbar = true;
        window.ShowActivated = true;
        window.Show();
        window.Activate();
        if (ready) SetMemoryTarget(false);
        _ = ShowLoginAsync();
    }

    private async Task ShowLoginAsync()
    {
        try
        {
            await browserGate.WaitAsync();
            try
            {
                if (disposed || !windowRequested || !window.IsVisible) return;
                if (!ready || TryGetCoreWebView2() == null)
                {
                    if (!await EnsureInitializedLockedAsync(manual: true) || disposed || !windowRequested || !window.IsVisible) return;
                }
                bool navigateToTarget = parkedIdle || parking || web.Source == null || IsParked(web.Source);
                if (!await WakeForNavigationAsync() || disposed || !windowRequested || !window.IsVisible) return;
                var core = TryGetCoreWebView2();
                if (core == null) return;
                if (navigateToTarget || web.Source == null || IsParked(web.Source)) core.Navigate(Target);
            }
            finally { browserGate.Release(); }
        }
        catch (Exception) { if (!disposed) Status?.Invoke("network"); }
    }

    private Task<bool> WakeForNavigationAsync()
    {
        if (!ready || disposed || TryGetCoreWebView2() == null) return Task.FromResult(false);
        parkingGeneration++;
        parkedIdle = false;
        canParkIdle = false;
        SetMemoryTarget(false);
        return Task.FromResult(!disposed);
    }

    private async Task ParkIdleAsync()
    {
        var previous = parkingTask;
        if (previous is { IsCompleted: false })
        {
            try { await previous; }
            catch (Exception) { }
            if (!ReferenceEquals(parkingTask, previous))
            {
                var replacement = parkingTask;
                if (replacement is { IsCompleted: false }) await replacement;
                return;
            }
        }
        if (!ready || busy || disposed || parkedIdle || !lastSourceVerified || !canParkIdle || window.IsVisible || App.Smoke || App.SsoCheck) return;
        parkingTask = ParkIdleCoreAsync();
        await parkingTask;
    }

    private async Task ParkIdleCoreAsync()
    {
        var core = TryGetCoreWebView2();
        if (core == null || !ready || disposed) return;
        parking = true;
        int generation = parkingGeneration;
        var ct = browserLifetime.Token;
        try
        {
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
            {
                if (!ReferenceEquals(sender, web.CoreWebView2)) return;
                completion.TrySetResult(e.IsSuccess);
            }
            core.NavigationCompleted += OnCompleted;
            using var reg = ct.Register(() => completion.TrySetCanceled(ct));
            try
            {
                core.Navigate(ParkedUri);
                var winner = await Task.WhenAny(completion.Task, Task.Delay(TimeSpan.FromSeconds(10), ct));
                if (disposed || ct.IsCancellationRequested || winner != completion.Task || !await completion.Task || generation != parkingGeneration || window.IsVisible) return;
            }
            finally { core.NavigationCompleted -= OnCompleted; }
            SetMemoryTarget(true);
            parkedIdle = generation == parkingGeneration && IsParked(web.Source) && !window.IsVisible;
        }
        catch (OperationCanceledException) when (disposed || ct.IsCancellationRequested)
        {
            parkedIdle = false;
        }
        catch (Exception)
        {
            parkedIdle = false;
            SetMemoryTarget(true);
        }
        finally { parking = false; }
        if (parkedIdle && ColdSleepEnabled && !windowRequested && !window.IsVisible && !busy && !disposed && !App.Smoke && !App.SsoCheck)
            _ = ColdSleepAfterIdleAsync(generation, ct);
    }

    private async Task ColdSleepAfterIdleAsync(int generation, CancellationToken ct)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), ct);
            await browserGate.WaitAsync(ct);
            try
            {
                if (disposed || ct.IsCancellationRequested || generation != parkingGeneration || !ColdSleepEnabled || !parkedIdle || windowRequested || window.IsVisible || busy || App.Smoke || App.SsoCheck)
                    return;
                ready = false;
                parkedIdle = false;
                canParkIdle = false;
                coldSleeping = true;
                needsRecreate = true;
                CancelBrowserLifetime();
                RecreateWebViewControl();
            }
            finally { browserGate.Release(); }
        }
        catch (OperationCanceledException) { }
        catch (Exception) { }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        parkingGeneration++;
        windowRequested = false;
        CancelBrowserLifetime();
        window.Closing -= KeepWindow;
        try { web.Dispose(); } catch (Exception) { }
        window.Close();
    }
}
