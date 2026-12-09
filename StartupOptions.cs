using System;
using System.IO;

namespace CopilotPulse;

public sealed class StartupOptions
{
    public bool ApplyUpdateRequested { get; init; }
    public string? ApplyUpdateTicketPath { get; init; }
    public bool ForceSoftwareRendering { get; init; }
    public bool Demo { get; init; }
    public string? UpdateReviewInstaller { get; init; }
    public bool Smoke { get; init; }
    public bool OpenLogin { get; init; }
    public bool HistoryAtStartup { get; set; }
    public bool SkinsAtStartup { get; init; }
    public bool MiniAtStartup { get; init; }
    public string? StartSkin { get; init; }
    public bool SsoCheck { get; init; }
    public string DataDirectory { get; init; } = "";
    public string? CapturePath { get; init; }
    public bool IsolatedInstance { get; init; }

    public string? AppearanceReviewPath { get; init; }
    public bool PerformanceReview { get; init; }
    public string? WorkspaceReviewPath { get; init; }
    public string? TasksReviewPath { get; init; }
    public string? SettingsReviewPath { get; init; }
    public string? MiniReviewPath { get; init; }
    public string? SkinReviewPath { get; init; }
    public string? MenuReviewPath { get; init; }
    public string? HistoryReviewPath { get; init; }

    public string? ActiveReviewDirectory =>
        WorkspaceReviewPath
        ?? AppearanceReviewPath
        ?? TasksReviewPath
        ?? SettingsReviewPath
        ?? MiniReviewPath
        ?? SkinReviewPath
        ?? HistoryReviewPath
        ?? MenuReviewPath;

    public bool IsReviewSession => ActiveReviewDirectory != null;

    public static StartupOptions Parse(
        string[] args,
        bool enableReviewHarness,
        bool isArm64Process,
        string? allowHardwareRenderingEnv,
        string? allowMultipleEnv,
        string defaultDataDirectory)
    {
        bool HasFlag(string flag) => Array.IndexOf(args, flag) >= 0;
        string? ArgValue(string flag)
        {
            int idx = Array.IndexOf(args, flag);
            return idx >= 0 && idx + 1 < args.Length ? args[idx + 1] : null;
        }
        string? PathArg(string flag)
        {
            string? raw = ArgValue(flag);
            return string.IsNullOrWhiteSpace(raw) ? null : Path.GetFullPath(raw);
        }

        bool hasApplyUpdate = HasFlag("--apply-update");
        string? applyUpdateTicketPath = hasApplyUpdate ? ArgValue("--apply-update") : null;

        bool forceSoftwareRendering = HasFlag("--review-software") ||
            (isArm64Process && !string.Equals(allowHardwareRenderingEnv, "1", StringComparison.Ordinal));

        bool demo = HasFlag("--demo");
        string? updateReviewInstaller = PathArg("--review-update");
        if (updateReviewInstaller != null) demo = true;

        bool smoke = HasFlag("--smoke");
        bool openLogin = HasFlag("--login");
        bool historyAtStartup = HasFlag("--history");
        bool skinsAtStartup = HasFlag("--skins");
        bool miniAtStartup = HasFlag("--mini");
        string? startSkin = ArgValue("--skin");

        bool ssoCheck = false;
        string dataDirectory = defaultDataDirectory;
        string? ssoDir = PathArg("--sso-check");
        if (ssoDir != null)
        {
            ssoCheck = true;
            smoke = true;
            dataDirectory = ssoDir;
        }

        string? capturePath = PathArg("--capture");

        string? appearanceReviewPath = null;
        bool performanceReview = false;
        string? workspaceReviewPath = null;
        string? tasksReviewPath = null;
        string? settingsReviewPath = null;
        string? miniReviewPath = null;
        string? skinReviewPath = null;
        string? menuReviewPath = null;
        string? historyReviewPath = null;

        if (enableReviewHarness)
        {
            appearanceReviewPath = PathArg("--review-appearance");
            if (appearanceReviewPath != null) demo = true;

            string? perfPath = PathArg("--review-performance");
            if (perfPath != null)
            {
                appearanceReviewPath = perfPath;
                performanceReview = true;
                demo = true;
            }

            workspaceReviewPath = PathArg("--review-workspace");
            if (workspaceReviewPath != null) demo = true;

            tasksReviewPath = PathArg("--review-tasks");
            if (tasksReviewPath != null) demo = true;

            settingsReviewPath = PathArg("--review-settings");
            if (settingsReviewPath != null) demo = true;

            miniReviewPath = PathArg("--review-mini");
            if (miniReviewPath != null) demo = true;

            skinReviewPath = PathArg("--review-skins");
            if (skinReviewPath != null) demo = true;

            menuReviewPath = PathArg("--review-menus");
            if (menuReviewPath != null) demo = true;

            historyReviewPath = PathArg("--review-history");
            if (historyReviewPath != null) demo = true;
        }

        bool isolated = demo || smoke || string.Equals(allowMultipleEnv, "1", StringComparison.Ordinal);

        return new StartupOptions
        {
            ApplyUpdateRequested = hasApplyUpdate,
            ApplyUpdateTicketPath = applyUpdateTicketPath,
            ForceSoftwareRendering = forceSoftwareRendering,
            Demo = demo,
            UpdateReviewInstaller = updateReviewInstaller,
            Smoke = smoke,
            OpenLogin = openLogin,
            HistoryAtStartup = historyAtStartup,
            SkinsAtStartup = skinsAtStartup,
            MiniAtStartup = miniAtStartup,
            StartSkin = startSkin,
            SsoCheck = ssoCheck,
            DataDirectory = dataDirectory,
            CapturePath = capturePath,
            IsolatedInstance = isolated,
            AppearanceReviewPath = appearanceReviewPath,
            PerformanceReview = performanceReview,
            WorkspaceReviewPath = workspaceReviewPath,
            TasksReviewPath = tasksReviewPath,
            SettingsReviewPath = settingsReviewPath,
            MiniReviewPath = miniReviewPath,
            SkinReviewPath = skinReviewPath,
            MenuReviewPath = menuReviewPath,
            HistoryReviewPath = historyReviewPath
        };
    }
}
