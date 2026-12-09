using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace CopilotPulse;

internal sealed record UpdateActions(
    Func<string, CancellationToken, Task<UpdateRelease?>> Check,
    Func<UpdateRelease, CancellationToken, Task<string>> Download,
    Func<string, UpdateRelease, Task> Apply,
    Action Complete);

internal sealed class UpdateViewModel : INotifyPropertyChanged
{
    private readonly Preferences preferences;
    private readonly UpdateActions actions;
    private readonly Action<Preferences> persistPreferences;
    private readonly Func<bool> isEnglish;

    private UpdateRelease? release;
    private string? installer;
    private string status;
    private bool busy, applying;

    public event PropertyChangedEventHandler? PropertyChanged;

    internal UpdateViewModel(
        Preferences preferences,
        UpdateRelease? initialRelease,
        string? initialInstaller,
        UpdateActions actions,
        Action<Preferences>? persistPreferences = null,
        Func<bool>? isEnglish = null)
    {
        this.preferences = preferences;
        this.actions = actions;
        this.persistPreferences = persistPreferences ?? (_ => { });
        this.isEnglish = isEnglish ?? (() => UiText.English);

        if (initialRelease != null && initialRelease.Repository == UpdatePolicy.Repository(preferences.UpdateRepository))
        {
            release = initialRelease;
            installer = initialInstaller;
            status = string.Format(CultureInfo.CurrentCulture, UiText.Get("Update_AvailableShort", En), release.Version);
        }
        else
        {
            status = UiText.Get("Update_InitialStatus", En);
        }
    }

    private bool En => isEnglish();

    public string Title => UiText.Get("Update_Title", En);
    public string Heading => UiText.Get("Update_Heading", En);
    public string VersionSummary => string.Format(CultureInfo.CurrentCulture, UiText.Get("Update_VersionSummaryFormat", En), UpdatePolicy.Current, PlatformRuntime.RuntimeBadge(En));
    public IReadOnlyList<string> Repositories { get; } = new[] { "andylu1988/copilot-pulse", "andylu_microsoft/copilot-pulse" };
    public string InstallButtonText => UiText.Get("Update_InstallButton", En);
    public string CheckButtonText => UiText.Get("Update_CheckButton", En);
    public string BrowserButtonText => UiText.Get("Update_BrowserButton", En);
    public string Footnote => UiText.Get("Update_Footnote", En);
    internal string ReleasePageUrl => UpdatePolicy.ReleasePage(preferences.UpdateRepository);

    public string SelectedRepository
    {
        get => UpdatePolicy.Repository(preferences.UpdateRepository);
        set
        {
            string normalized = UpdatePolicy.Repository(value);
            if (string.Equals(preferences.UpdateRepository, normalized, StringComparison.Ordinal)) return;
            preferences.UpdateRepository = normalized;
            persistPreferences(preferences);
            release = null;
            installer = null;
            Status = UiText.Get("Update_PromptSelectCheck", En);
            Notify();
        }
    }

    public string Status
    {
        get => status;
        private set
        {
            if (status == value) return;
            status = value;
            Notify();
        }
    }

    public bool IsInteractive => !busy;
    internal bool IsApplying => applying;

    internal async Task CheckAsync(CancellationToken cancel)
    {
        if (busy) return;
        SetBusy(true);
        release = null;
        installer = null;
        Status = UiText.Get("Update_Checking", En);
        try
        {
            release = await actions.Check(preferences.UpdateRepository, cancel);
            if (!cancel.IsCancellationRequested)
            {
                Status = release == null
                    ? UiText.Get("Update_CheckUpToDate", En)
                    : string.Format(CultureInfo.CurrentCulture, UiText.Get("Update_AvailableSelectUpdate", En), release.Version);
            }
        }
        catch (Exception)
        {
            if (!cancel.IsCancellationRequested) Status = UiText.Get("Update_CheckFailed", En);
        }
        finally
        {
            SetBusy(false);
        }
    }

    internal async Task UpdateAsync(CancellationToken cancel)
    {
        if (busy) return;
        SetBusy(true);
        string phase = "check";
        try
        {
            Status = UiText.Get("Update_CheckingLatest", En);
            var latest = await actions.Check(preferences.UpdateRepository, cancel);
            if (cancel.IsCancellationRequested) return;
            if (latest == null)
            {
                Status = UiText.Get("Update_AlreadyLatest", En);
                return;
            }
            if (release != latest) installer = null;
            release = latest;
            phase = "download";
            Status = string.Format(CultureInfo.CurrentCulture, UiText.Get("Update_Downloading", En), latest.Version);
            if (installer == null || !File.Exists(installer)) installer = await actions.Download(latest, cancel);
            if (cancel.IsCancellationRequested) return;
            phase = "install";
            applying = true;
            Status = UiText.Get("Update_Installing", En);
            await actions.Apply(installer, latest);
            applying = false;
            actions.Complete();
        }
        catch (Exception)
        {
            installer = null;
            if (!cancel.IsCancellationRequested)
            {
                Status = phase switch
                {
                    "check" => UiText.Get("Update_CheckFailed", En),
                    "download" => UiText.Get("Update_DownloadFailed", En),
                    _ => UiText.Get("Update_InstallFailed", En)
                };
            }
        }
        finally
        {
            applying = false;
            SetBusy(false);
        }
    }

    private void SetBusy(bool value)
    {
        if (busy == value) return;
        busy = value;
        Notify(nameof(IsInteractive));
    }

    private void Notify([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
