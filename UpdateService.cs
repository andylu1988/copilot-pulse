using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace CopilotPulse;

public sealed record UpdateRelease(Version Version, string Tag, string Repository, string AssetName, string DownloadUrl, string Digest);

public static class UpdatePolicy
{
    public static readonly Version Current = NormalizeVersion(typeof(UpdatePolicy).Assembly.GetName().Version ?? throw new InvalidOperationException("Application version unavailable."));
    public static Version NormalizeVersion(Version version) => new(version.Major, version.Minor, Math.Max(0, version.Build));
    public static bool InstalledVersionMatches(string application, Version expected)
    {
        string library = Path.Combine(Path.GetDirectoryName(application)!, "CopilotPulse.dll");
        if (!File.Exists(library)) return false;
        var info = FileVersionInfo.GetVersionInfo(library);
        return NormalizeVersion(new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart)) == NormalizeVersion(expected);
    }
    public static string Repository(string value) => value == "andylu_microsoft/copilot-pulse" ? value : "andylu1988/copilot-pulse";
    public static string ReleasePage(string repository) => "https://github.com/" + Repository(repository) + "/releases/latest";
    public static UpdateRelease? Parse(string json, string repository, Version current, Architecture? osArchitecture = null, Architecture? processArchitecture = null)
    {
        repository = Repository(repository);
        var osArch = osArchitecture ?? PlatformRuntime.OsArchitecture;
        var procArch = processArchitecture ?? PlatformRuntime.ProcessArchitecture;
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean()) return null;
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Regex.IsMatch(tag, @"^v?\d+\.\d+\.\d+$") || !Version.TryParse(tag.TrimStart('v'), out var version) || version <= current) return null;
        string arch = PlatformRuntime.InstallerArch(osArch);
        var candidates = new List<string>
        {
            $"CopilotPulse-{version}-{arch}.zip",
            $"CopilotPulse-Setup-{version}-{arch}.exe"
        };
        if (osArch == Architecture.Arm64 && procArch != Architecture.Arm64)
        {
            candidates.Add($"CopilotPulse-{version}-x64.zip");
            candidates.Add($"CopilotPulse-Setup-{version}-x64.exe");
        }
        var assets = root.GetProperty("assets");
        foreach (string name in candidates)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                if (asset.GetProperty("name").GetString() != name) continue;
                string url = asset.GetProperty("browser_download_url").GetString() ?? "";
                if (!url.StartsWith($"https://github.com/{repository}/releases/download/{tag}/", StringComparison.Ordinal) || !url.EndsWith("/" + name, StringComparison.Ordinal)) throw new InvalidDataException("Unexpected release download URL.");
                string digest = asset.TryGetProperty("digest", out var hash) ? hash.GetString() ?? "" : "";
                if (!Regex.IsMatch(digest, @"^sha256:[a-fA-F0-9]{64}$")) throw new InvalidDataException("Release has no SHA256 digest. Use the browser download option.");
                if (asset.GetProperty("size").GetInt64() is <= 0 or > 209715200) throw new InvalidDataException("Unexpected installer size.");
                return new UpdateRelease(version, tag, repository, name, url, digest[7..]);
            }
        }
        throw new InvalidDataException($"This release has no Windows {(osArch == Architecture.Arm64 ? "ARM64" : "x64")} installer.");
    }
    public static readonly TimeSpan StagingRetention = TimeSpan.FromHours(24);
    public static string UpdateStagingRoot => Path.Combine(Path.GetTempPath(), "CopilotPulse-update");
    public static bool ShouldExcludeFromRuntimeCopy(string name, bool isDirectory)
    {
        if (isDirectory)
            return name.Equals("history", StringComparison.OrdinalIgnoreCase)
                || name.Equals("WebView2", StringComparison.OrdinalIgnoreCase)
                || name.Equals("migration-backups", StringComparison.OrdinalIgnoreCase)
                || name.Equals("sampling", StringComparison.OrdinalIgnoreCase)
                || name.Equals("archives", StringComparison.OrdinalIgnoreCase)
                || name.Equals("skins", StringComparison.OrdinalIgnoreCase);
        return name.Equals("preferences.json", StringComparison.OrdinalIgnoreCase)
            || name.Equals("consumption.json", StringComparison.OrdinalIgnoreCase)
            || name.Equals("connection.json", StringComparison.OrdinalIgnoreCase)
            || name.Equals("instance.lock", StringComparison.OrdinalIgnoreCase)
            || name.Equals("tasks.json", StringComparison.OrdinalIgnoreCase)
            || name.Equals("reminders.json", StringComparison.OrdinalIgnoreCase)
            || name.Equals("update-state.json", StringComparison.OrdinalIgnoreCase)
            || name.Equals("migration.json", StringComparison.OrdinalIgnoreCase)
            || name.Equals("smoke-result.json", StringComparison.OrdinalIgnoreCase)
            || name.Equals("status-summary.json", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".log", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".lock", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase);
    }
    public static int CleanupStaleStaging(string? root = null, TimeSpan? maxAge = null, DateTimeOffset? now = null, string? currentBaseDirectory = null)
    {
        string targetRoot = Path.GetFullPath(root ?? UpdateStagingRoot);
        if (!Directory.Exists(targetRoot)) return 0;
        TimeSpan retention = maxAge ?? StagingRetention;
        if (retention < TimeSpan.Zero) retention = TimeSpan.Zero;
        DateTime cutoffUtc = (now ?? DateTimeOffset.UtcNow).UtcDateTime - retention;
        string? protectedBase = null;
        string? candidateBase = currentBaseDirectory ?? AppContext.BaseDirectory;
        if (!string.IsNullOrWhiteSpace(candidateBase))
            protectedBase = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidateBase));
        int removed = 0;
        foreach (string directory in Directory.EnumerateDirectories(targetRoot))
        {
            try
            {
                var info = new DirectoryInfo(directory);
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                string full = Path.TrimEndingDirectorySeparator(info.FullName);
                if (protectedBase != null && (string.Equals(protectedBase, full, StringComparison.OrdinalIgnoreCase) ||
                    protectedBase.StartsWith(full + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                    continue;
                DateTime newestUtc = info.LastWriteTimeUtc;
                foreach (var entry in info.EnumerateFileSystemInfos("*", SearchOption.TopDirectoryOnly))
                {
                    if (entry.LastWriteTimeUtc > newestUtc) newestUtc = entry.LastWriteTimeUtc;
                }
                if (newestUtc > cutoffUtc) continue;
                Directory.Delete(full, true);
                removed++;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return removed;
    }
    public static async Task VerifyAsync(string path, string digest, bool verifyAuthenticode = false, string? currentExecutablePath = null)
    {
        using (var stream = File.OpenRead(path))
        {
            if (stream.Length is <= 0 or > 209715200) throw new InvalidDataException("Unexpected installer size.");
            string actual = Convert.ToHexString(await SHA256.HashDataAsync(stream));
            if (!string.Equals(actual, digest, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Installer SHA256 verification failed. Download again.");
        }
        if (verifyAuthenticode && OperatingSystem.IsWindows() && !string.Equals(Path.GetExtension(path), ".zip", StringComparison.OrdinalIgnoreCase))
        {
            string? running = currentExecutablePath ?? Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(running) && File.Exists(running))
            {
                AuthenticodePolicy.EnsureUpdateSignatureCompatible(
                    AuthenticodePolicy.Inspect(running),
                    AuthenticodePolicy.Inspect(path));
            }
        }
    }

    public static void ExtractZipSafely(string zipPath, string destinationDirectory)
    {
        string destRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destinationDirectory)) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(destRoot);
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            string target = Path.GetFullPath(Path.Combine(destRoot, entry.FullName));
            if (!target.StartsWith(destRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Archive contains an invalid path.");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: true);
        }
    }
}

internal sealed class UpdateService
{
    private static readonly HttpClient http = new() { Timeout = TimeSpan.FromMinutes(3) };
    internal async Task<UpdateRelease?> CheckAsync(string repository, CancellationToken cancel)
    {
        var latest = await LatestAsync(repository, cancel);
        return latest?.Version > UpdatePolicy.Current ? latest : null;
    }
    internal async Task<UpdateRelease?> LatestAsync(string repository, CancellationToken cancel)
    {
        repository = UpdatePolicy.Repository(repository);
        string json;
        bool useCli = repository == "andylu_microsoft/copilot-pulse";
        if (useCli)
            json = await CliAsync(new[] { "api", $"repos/{repository}/releases/latest" }, cancel);
        else
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repository}/releases/latest");
            request.Headers.UserAgent.ParseAdd("CopilotPulse/" + UpdatePolicy.Current);
            using var response = await http.SendAsync(request, cancel);
            response.EnsureSuccessStatusCode();
            json = await response.Content.ReadAsStringAsync(cancel);
        }
        return UpdatePolicy.Parse(json, repository, new Version(0, 0, 0));
    }
    internal async Task<string> DownloadAsync(UpdateRelease release, CancellationToken cancel)
    {
        string directory = Path.Combine(UpdatePolicy.UpdateStagingRoot, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, release.AssetName);
        try
        {
            if (release.Repository == "andylu_microsoft/copilot-pulse") await CliAsync(new[] { "release", "download", release.Tag, "--repo", release.Repository, "--pattern", release.AssetName, "--dir", directory }, cancel);
            else
            {
                using var response = await http.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancel);
                response.EnsureSuccessStatusCode();
                using var input = await response.Content.ReadAsStreamAsync(cancel);
                using var output = File.Create(path);
                var buffer = new byte[81920]; long total = 0; int read;
                while ((read = await input.ReadAsync(buffer, cancel)) > 0)
                {
                    total += read;
                    if (total > 209715200) throw new InvalidDataException("Installer too large.");
                    await output.WriteAsync(buffer.AsMemory(0, read), cancel);
                }
            }
            await UpdatePolicy.VerifyAsync(path, release.Digest, verifyAuthenticode: true);
            return path;
        }
        catch
        {
            try { if (Directory.Exists(directory)) Directory.Delete(directory, true); } catch { }
            throw;
        }
    }
    private static async Task<string> CliAsync(IEnumerable<string> arguments, CancellationToken cancel)
    {
        var start = new ProcessStartInfo("gh") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("GitHub CLI unavailable.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            string result = await stdout; await stderr;
            if (process.ExitCode != 0) throw new IOException("GitHub access unavailable. Use an authorized CLI account or browser download.");
            return result;
        }
        catch { if (!process.HasExited) process.Kill(true); throw; }
    }
}
