using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;

namespace CopilotPulse;

public partial class App : Application
{
    internal static void TraceStartup(string stage)
    {
        if (Environment.GetEnvironmentVariable("COPILOTPULSE_TRACE_STARTUP") is not string path || string.IsNullOrWhiteSpace(path)) return;
        try { File.AppendAllText(path, $"{DateTimeOffset.UtcNow:O} {stage}\n"); } catch { }
    }

    private SingleInstanceGuard? singleInstance;
    private bool recoveringRenderThread;

    public static StartupOptions Options { get; private set; } = StartupOptions.Parse(
        Array.Empty<string>(), false, false, null, null, DataStorage.SharedDirectory);

    public static string DataDirectory => Options.DataDirectory;
    public static string WebViewDirectory => Path.Combine(SsoCheck ? DataDirectory : DataStorage.LegacyDirectory, "WebView2");
    public static string? UpdateReviewInstaller => Options.UpdateReviewInstaller;
    public static bool Demo => Options.Demo;
    public static string? CapturePath => Options.CapturePath;
    public static bool Smoke => Options.Smoke;
    public static bool OpenLogin => Options.OpenLogin;
    public static bool HistoryAtStartup { get => Options.HistoryAtStartup; private set => Options.HistoryAtStartup = value; }
    public static bool SkinsAtStartup => Options.SkinsAtStartup;
    public static bool MiniAtStartup => Options.MiniAtStartup;
    public static string? StartSkin => Options.StartSkin;
    public static bool SsoCheck => Options.SsoCheck;

#if ENABLE_REVIEW_HARNESS
    public static string? MenuReviewPath => Options.MenuReviewPath;
    public static string? HistoryReviewPath => Options.HistoryReviewPath;
    public static string? SkinReviewPath => Options.SkinReviewPath;
    public static string? SettingsReviewPath => Options.SettingsReviewPath;
    public static string? MiniReviewPath => Options.MiniReviewPath;
    public static string? TasksReviewPath => Options.TasksReviewPath;
    public static string? AppearanceReviewPath => Options.AppearanceReviewPath;
    public static string? WorkspaceReviewPath => Options.WorkspaceReviewPath;
    public static bool PerformanceReview => Options.PerformanceReview;
#endif

    protected override async void OnStartup(StartupEventArgs e)
    {
#if ENABLE_REVIEW_HARNESS
        const bool reviewHarness = true;
#else
        const bool reviewHarness = false;
#endif
        Options = StartupOptions.Parse(
            e.Args,
            reviewHarness,
            PlatformRuntime.IsArm64Process,
            Environment.GetEnvironmentVariable("COPILOTPULSE_ALLOW_HARDWARE_RENDERING"),
            Environment.GetEnvironmentVariable("COPILOTPULSE_ALLOW_MULTIPLE"),
            DataStorage.SharedDirectory);
        Store.DataDirectoryProvider = () => DataDirectory;

        try
        {
            if (Options.ForceSoftwareRendering)
                System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;

            if (Options.ApplyUpdateRequested)
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                UiText.Language = Store.Read<Preferences>("preferences.json")?.Language == "en" ? "en" : "zh-CN";
                int result = !string.IsNullOrEmpty(Options.ApplyUpdateTicketPath)
                    ? await UpdateHandoff.ApplyAsync(Options.ApplyUpdateTicketPath)
                    : 1;
                Shutdown(result);
                return;
            }

            base.OnStartup(e);
            TraceStartup("startup");

            string? lockDirectory = !Demo && !Smoke ? DataDirectory : null;
            if (!Demo) Directory.CreateDirectory(DataDirectory);
            if (!SingleInstanceGuard.TryAcquire(Options.IsolatedInstance, lockDirectory, out singleInstance))
            {
                TraceStartup("mutex");
                if (!SingleInstanceGuard.TrySignalExistingInstance())
                {
                    if (Store.Read<Preferences>("preferences.json")?.Language is string savedLang)
                        UiText.Language = savedLang == "en" ? "en" : "zh-CN";
                    MessageBox.Show(UiText.Get("App_AlreadyRunning"), "Copilot Pulse");
                }
                Shutdown();
                return;
            }
            TraceStartup("mutex");

            if (!Demo && !Smoke)
            {
                var migration = DataStorage.Migrate(DataDirectory, DataStorage.LegacySources());
                TraceStartup("migration complete");
                if (migration.Imported > 0) HistoryAtStartup = true;
            }

            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            {
                if (args.ExceptionObject is Exception exception)
                    ErrorLogPolicy.TryAppend(DataDirectory, "appdomain", exception);
            };
            TaskScheduler.UnobservedTaskException += (_, args) =>
            {
                ErrorLogPolicy.TryAppend(DataDirectory, "task", args.Exception);
                args.SetObserved();
            };
            DispatcherUnhandledException += (_, args) =>
            {
                if (Demo)
                {
                    if (Options.ActiveReviewDirectory is string review)
                    {
                        Directory.CreateDirectory(review);
                        File.WriteAllText(Path.Combine(review, "review-error.txt"), args.Exception.ToString());
                    }
                    args.Handled = true;
                    Shutdown(1);
                    return;
                }
                if (!Demo && ErrorLogPolicy.IsRenderThreadFailure(args.Exception))
                {
                    if (recoveringRenderThread) { args.Handled = true; return; }
                    recoveringRenderThread = true;
                    ErrorLogPolicy.TryAppend(DataDirectory, "render-thread", args.Exception);
                    TraceStartup($"render-thread failure 0x{args.Exception.HResult:X8}");
                    args.Handled = true;
                    singleInstance?.Dispose();
                    singleInstance = null;
                    if (Environment.GetEnvironmentVariable("COPILOTPULSE_RENDER_RECOVERY") != "1"
                        && Environment.ProcessPath is string exePath
                        && !string.IsNullOrWhiteSpace(exePath))
                    {
                        try
                        {
                            var psi = new ProcessStartInfo(exePath, "--review-software") { UseShellExecute = false };
                            psi.Environment["COPILOTPULSE_RENDER_RECOVERY"] = "1";
                            Process.Start(psi);
                        }
                        catch { }
                        Environment.Exit(0);
                        return;
                    }
                    MessageBox.Show(UiText.Get("App_ComponentError"), "Copilot Pulse");
                    Environment.Exit(1);
                    return;
                }
                ErrorLogPolicy.TryAppend(DataDirectory, "dispatcher", args.Exception);
                TraceStartup($"dispatcher exception {args.Exception.GetType().Name} (0x{args.Exception.HResult:X8})\n{args.Exception.StackTrace}");
                MessageBox.Show(UiText.Get("App_ComponentError"), "Copilot Pulse");
                args.Handled = true;
            };

#if ENABLE_REVIEW_HARNESS
            var startup = Stopwatch.StartNew();
            bool prepareMatrix = AppearanceReviewPath != null || StartSkin == "matrix";
#else
            bool prepareMatrix = StartSkin == "matrix";
#endif
            if (prepareMatrix)
            {
                DisplayArt.PrepareMatrix();
                TraceStartup("matrix prepared");
            }
            else TraceStartup("matrix deferred");
#if ENABLE_REVIEW_HARNESS
            if (AppearanceReviewPath != null)
            {
                Directory.CreateDirectory(AppearanceReviewPath);
                File.WriteAllText(Path.Combine(AppearanceReviewPath, "atlas-timing.txt"), $"Atlas initialization: {startup.Elapsed.TotalMilliseconds:0.0} ms\n");
            }
#endif

            var window = new MainWindow();
            TraceStartup("window constructed");
            MainWindow = window;
            singleInstance.ListenForActivation(() => Dispatcher.BeginInvoke(() => (MainWindow as MainWindow)?.ActivateFromSecondInstance()));
            window.Show();
            TraceStartup("window shown");
        }
        catch (Exception ex)
        {
            ErrorLogPolicy.TryAppend(DataDirectory, "startup", ex);
            if (Store.Read<Preferences>("preferences.json")?.Language is string savedLang)
                UiText.Language = savedLang == "en" ? "en" : "zh-CN";
            MessageBox.Show(UiText.Get("App_ComponentError"), "Copilot Pulse");
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        singleInstance?.Dispose();
        singleInstance = null;
        base.OnExit(e);
    }
}
