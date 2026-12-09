using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;

namespace CopilotPulse;

public sealed record DiagnosticCheck(string Name, string State, string Detail);
public sealed record DiagnosticReport(DateTimeOffset CheckedUtc, string Version, string TimeZone, bool Demo, IReadOnlyList<DiagnosticCheck> Checks);
public sealed record DiagnosticCheckViewItem(string Header, string Detail, string State)
{
    public string DisplayText => $"{Header}\n{Detail}";
}

internal sealed class DiagnosticsViewModel : INotifyPropertyChanged
{
    private readonly Func<Task<DiagnosticReport>> diagnose;
    private readonly Func<bool> isEnglish;
    private readonly Func<bool> isClosed;

    private DiagnosticReport? report;
    private string statusMessage = "";
    private Task? activeReload;

    public event PropertyChangedEventHandler? PropertyChanged;

    internal DiagnosticsViewModel(
        Func<Task<DiagnosticReport>> diagnose,
        Func<bool>? isEnglish = null,
        Func<bool>? isClosed = null)
    {
        this.diagnose = diagnose;
        this.isEnglish = isEnglish ?? (() => UiText.English);
        this.isClosed = isClosed ?? (() => false);
    }

    private bool En => isEnglish();

    public string Title => UiText.Get("Diag_Title", En);
    public string Heading => UiText.Get("Diag_Heading", En);
    public string CheckAgainButtonText => UiText.Get("Diag_CheckAgainButton", En);
    public string SignInButtonText => UiText.Get("Diag_SignInButton", En);
    public string RefreshButtonText => UiText.Get("Diag_RefreshButton", En);
    public string CloseButtonText => UiText.Get("Diag_CloseButton", En);
    public string ExportButtonText => UiText.Get("Diag_ExportButton", En);
    public string PrivacyNotice => UiText.Get("Diag_PrivacyNotice", En);
    internal string SaveFailedMessage => UiText.Get("Diag_SaveFailed", En);

    public ObservableCollection<DiagnosticCheckViewItem> Checks { get; } = new();

    public DiagnosticReport? Report
    {
        get => report;
        private set
        {
            report = value;
            Notify();
            Notify(nameof(HasReport));
        }
    }

    public bool HasReport => report != null;

    public string StatusMessage
    {
        get => statusMessage;
        private set
        {
            if (statusMessage == value) return;
            statusMessage = value;
            Notify();
            Notify(nameof(HasStatusMessage));
        }
    }

    public bool HasStatusMessage => !string.IsNullOrEmpty(statusMessage);

    internal Task ReloadAsync()
    {
        if (isClosed()) return Task.CompletedTask;
        if (activeReload is { IsCompleted: false }) return activeReload;
        return activeReload = ReloadCoreAsync();
    }

    private async Task ReloadCoreAsync()
    {
        try
        {
            var loaded = await diagnose();
            if (isClosed()) return;
            Checks.Clear();
            Report = loaded;
            StatusMessage = "";
            foreach (var c in loaded.Checks)
            {
                Checks.Add(new DiagnosticCheckViewItem($"{c.State} · {c.Name}", c.Detail, c.State));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            if (!isClosed())
            {
                Checks.Clear();
                Report = null;
                StatusMessage = UiText.Get("Diag_Unavailable", En);
            }
        }
        finally
        {
            activeReload = null;
        }
    }

    internal string SerializeReport() => Report == null ? "" : JsonSerializer.Serialize(Report, Store.Json);

    private void Notify([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
