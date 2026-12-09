using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace CopilotPulse;

internal sealed class AboutViewModel : INotifyPropertyChanged
{
    private readonly Preferences preferences;
    private readonly Func<string, CancellationToken, Task<Version?>> fetchLatest;
    private readonly Func<bool> isDemoOrSmoke;
    private readonly Func<bool> isEnglish;

    private string cloudVersion;
    private string checkedAt = "—";
    private string status = "";
    private bool checking;
    private Task? activeCheck;

    public event PropertyChangedEventHandler? PropertyChanged;

    internal AboutViewModel(
        Preferences preferences,
        Func<string, CancellationToken, Task<Version?>> fetchLatest,
        Func<bool>? isDemoOrSmoke = null,
        Func<bool>? isEnglish = null)
    {
        this.preferences = preferences;
        this.fetchLatest = fetchLatest;
        this.isDemoOrSmoke = isDemoOrSmoke ?? (() => false);
        this.isEnglish = isEnglish ?? (() => UiText.English);
        cloudVersion = UiText.Get("About_WaitingCheck", En);
    }

    private bool En => isEnglish();

    public string Title => UiText.Get("About_Title", En);
    public string Tagline => UiText.Get("About_Tagline", En);
    public string LocalVersionLabel => UiText.Get("About_LocalVersionLabel", En);
    public string CloudVersionLabel => UiText.Get("About_CloudVersionLabel", En);
    public string LastCheckedLabel => UiText.Get("About_LastCheckedLabel", En);
    public string AuthorLabel => UiText.Get("About_AuthorLabel", En);
    public string UpdateSourceLabel => UiText.Get("About_UpdateSourceLabel", En);
    public string CheckButtonText => UiText.Get("About_CheckButton", En);
    public string OnlineUpdatesButtonText => UiText.Get("About_OnlineUpdatesButton", En);
    public string ProjectButtonText => UiText.Get("About_ProjectButton", En);
    public string Footnote => UiText.Get("About_Footnote", En);
    public string LocalVersionText => $"{UpdatePolicy.Current} · {PlatformRuntime.RuntimeBadge(En)}";
    public string RepositoryText => UpdatePolicy.Repository(preferences.UpdateRepository);

    public string CloudVersion
    {
        get => cloudVersion;
        private set
        {
            if (cloudVersion == value) return;
            cloudVersion = value;
            Notify();
        }
    }

    public string CheckedAt
    {
        get => checkedAt;
        private set
        {
            if (checkedAt == value) return;
            checkedAt = value;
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

    public bool IsRefreshEnabled => !checking;

    internal Task CheckLatestAsync(CancellationToken cancel)
    {
        if (cancel.IsCancellationRequested) return Task.CompletedTask;
        if (activeCheck is { IsCompleted: false }) return activeCheck;
        return activeCheck = CheckLatestCoreAsync(cancel);
    }

    private async Task CheckLatestCoreAsync(CancellationToken cancel)
    {
        SetChecking(true);
        Status = UiText.Get("About_CheckingStatus", En);
        try
        {
            bool demo = isDemoOrSmoke();
            Version? latest = demo
                ? UpdatePolicy.Current
                : await fetchLatest(preferences.UpdateRepository, cancel);
            if (cancel.IsCancellationRequested) return;

            CloudVersion = latest?.ToString() ?? UiText.Get("About_NoStableInstaller", En);
            CheckedAt = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz");
            string text = latest == null
                ? UiText.Get("About_NoStablePublished", En)
                : latest > UpdatePolicy.Current
                    ? UiText.Get("About_NewVersionAvailable", En)
                    : UiText.Get("About_UpToDate", En);
            if (demo) text += UiText.Get("About_DemoSuffix", En);
            Status = text;
        }
        catch (Exception)
        {
            if (!cancel.IsCancellationRequested)
            {
                CloudVersion = UiText.Get("About_Unavailable", En);
                Status = UiText.Get("About_CheckFailedStatus", En);
            }
        }
        finally
        {
            activeCheck = null;
            SetChecking(false);
        }
    }

    private void SetChecking(bool value)
    {
        if (checking == value) return;
        checking = value;
        Notify(nameof(IsRefreshEnabled));
    }

    private void Notify([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
