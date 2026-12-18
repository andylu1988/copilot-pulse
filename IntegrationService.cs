using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CopilotPulse;

public sealed record StatusSummarySnapshot(
    string Version,
    string Status,
    DateTimeOffset UpdatedAtUtc,
    decimal? MonthTotal,
    decimal? TodayDelta,
    decimal? BurnRatePerHour,
    string? ActiveTaskName,
    decimal? ActiveTaskDelta,
    bool WarningActive,
    bool HideAmounts,
    string? TopModelName = null,
    double? TopModelSharePercent = null,
    IReadOnlyList<ModelSpend>? Models = null);

public static class IntegrationService
{
    private static readonly HttpClient SharedClient = new() { Timeout = TimeSpan.FromSeconds(5) };

    public static StatusSummarySnapshot BuildStatusSummary(
        Consumption? data,
        string status,
        Preferences preferences,
        decimal? todayDelta,
        decimal? burnRatePerHour,
        MeasurementTask? activeTask,
        decimal? activeTaskDelta,
        bool warningActive,
        DateTimeOffset nowUtc)
    {
        bool hide = preferences.HideAmounts;
        var modelSummary = ModelSpendAnalytics.Summarize(data);
        return new StatusSummarySnapshot(
            UpdatePolicy.Current.ToString(),
            string.IsNullOrEmpty(status) ? "connecting" : status,
            (data?.FetchedAt ?? nowUtc).ToUniversalTime(),
            hide || data == null ? null : data.Total,
            hide ? null : todayDelta,
            hide ? null : burnRatePerHour,
            activeTask?.Name,
            hide ? null : activeTaskDelta,
            warningActive,
            hide,
            modelSummary?.TopModel?.Name,
            modelSummary?.TopModel is { } top ? Math.Round(top.SharePercent, 1) : null,
            hide || modelSummary == null ? null : data!.Models);
    }

    public static void WriteStatusSummary(string directory, StatusSummarySnapshot snapshot)
    {
        Directory.CreateDirectory(directory);
        Store.WriteTo(directory, "status-summary.json", snapshot);
    }

    public static string BuildWebhookPayloadJson(
        string eventKey,
        string title,
        string body,
        bool isWarning,
        DateTimeOffset nowUtc) =>
        JsonSerializer.Serialize(new
        {
            @event = eventKey,
            title,
            message = body,
            text = $"{title}: {body}",
            severity = isWarning ? "warning" : "info",
            version = UpdatePolicy.Current.ToString(),
            timestampUtc = nowUtc.ToUniversalTime()
        }, Store.Json);

    public static async Task<(bool Ok, string Message)> SendWebhookAsync(
        string? url,
        string eventKey,
        string title,
        string body,
        bool isWarning,
        DateTimeOffset nowUtc,
        HttpClient? client = null,
        CancellationToken cancellationToken = default)
    {
        if (!SettingsPolicy.IsValidWebhookUrl(url))
            return (false, UiText.T("Webhook 地址无效：仅支持 https://（或本机 http://localhost）。", "Invalid webhook URL: use https:// (or local http://localhost)."));

        string payload = BuildWebhookPayloadJson(eventKey, title, body, isWarning, nowUtc);
        var http = client ?? SharedClient;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using var content = new StringContent(payload, Encoding.UTF8, "application/json");
            using var response = await http.PostAsync(url!.Trim(), content, cts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return (false, UiText.T($"Webhook 返回 HTTP {(int)response.StatusCode}", $"Webhook returned HTTP {(int)response.StatusCode}"));
            return (true, UiText.T("Webhook 发送成功。", "Webhook sent."));
        }
        catch (OperationCanceledException)
        {
            return (false, UiText.T("Webhook 请求超时。", "Webhook request timed out."));
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException)
        {
            return (false, UiText.T("Webhook 发送失败，请检查地址和网络。", "Webhook failed; check URL and network."));
        }
    }

    public static string TerminalSnippet(string kind, string summaryPath)
    {
        string escaped = (summaryPath ?? "").Replace("'", "''");
        string escapedFwd = (summaryPath ?? "").Replace("\\", "/");
        return kind switch
        {
            "ohmyposh" =>
                "{\n" +
                "  \"type\": \"command\",\n" +
                "  \"style\": \"powerline\",\n" +
                "  \"foreground\": \"#78EFB0\",\n" +
                "  \"background\": \"#101B18\",\n" +
                "  \"properties\": {\n" +
                "    \"shell\": \"pwsh\",\n" +
                $"    \"command\": \"if (Test-Path '{escaped}') {{ $s = Get-Content '{escaped}' -Raw | ConvertFrom-Json; if ($null -ne $s.MonthTotal) {{ $t = if ($null -ne $s.TodayDelta) {{ ' (+$' + [math]::Round($s.TodayDelta, 2) + ')' }} else {{ '' }}; Write-Output ('⚡ $' + [math]::Round($s.MonthTotal, 2) + $t) }} }}\"\n" +
                "  }\n" +
                "}",
            "starship" =>
                "[custom.copilot_pulse]\n" +
                $"command = \"pwsh -NoProfile -Command \\\"if (Test-Path '{escapedFwd}') {{ $s = Get-Content '{escapedFwd}' -Raw | ConvertFrom-Json; if ($null -ne $s.MonthTotal) {{ $d = if ($null -ne $s.TodayDelta) {{ ' (+$' + [math]::Round($s.TodayDelta,2) + ')' }} else {{ '' }}; Write-Output ('⚡ $' + [math]::Round($s.MonthTotal,2) + $d) }} }}\\\"\"\n" +
                $"when = \"test -f '{escapedFwd}'\"\n" +
                "style = \"bold green\"",
            _ =>
                "# Add to your PowerShell $PROFILE:\n" +
                "function Get-CopilotPulsePrompt {\n" +
                $"    $p = '{escaped}'\n" +
                "    if (-not (Test-Path $p)) { return '' }\n" +
                "    try {\n" +
                "        $s = Get-Content $p -Raw | ConvertFrom-Json\n" +
                "        if ($null -eq $s.MonthTotal) { return '' }\n" +
                "        $d = if ($null -ne $s.TodayDelta) { \" (+`$([math]::Round($s.TodayDelta, 2)))\" } else { '' }\n" +
                "        return \"⚡ `$([math]::Round($s.MonthTotal, 2))$d\"\n" +
                "    } catch { return '' }\n" +
                "}\n"
        };
    }
}
