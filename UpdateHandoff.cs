using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace CopilotPulse;

internal sealed record UpdateTicket(int ParentId, DateTime ParentStartedUtc, string Application, string Installer, string Digest, string ExpectedVersion, string[] RestartArguments);

internal static class UpdateHandoff
{
    // Run a copy of the current client outside its install directory so setup can replace all files.
    internal static async Task LaunchAsync(string installer, UpdateRelease release, string[]? reviewArguments = null)
    {
        string application = Environment.ProcessPath ?? throw new IOException("Application path unavailable.");
        await UpdatePolicy.VerifyAsync(installer, release.Digest, verifyAuthenticode: true, currentExecutablePath: application);
        string stage = Path.Combine(UpdatePolicy.UpdateStagingRoot, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            await Task.Run(() => CopyRuntime(AppContext.BaseDirectory, stage));
            using var parent = Process.GetCurrentProcess();
            string ticketPath = Path.Combine(stage, "update-ticket.json");
            File.WriteAllText(ticketPath, JsonSerializer.Serialize(new UpdateTicket(parent.Id, parent.StartTime.ToUniversalTime(), application, Path.GetFullPath(installer), release.Digest, release.Version.ToString(), reviewArguments ?? Array.Empty<string>())));
            var start = new ProcessStartInfo(Path.Combine(stage, "CopilotPulse.exe")) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = stage };
            start.ArgumentList.Add("--apply-update"); start.ArgumentList.Add(ticketPath);
            using var helper = Process.Start(start) ?? throw new IOException("Update helper unavailable.");
            for (int n = 0; n < 150; n++)
            {
                if (File.Exists(ticketPath + ".ready")) return;
                if (helper.HasExited) throw new IOException("Update helper failed to start.");
                await Task.Delay(100);
            }
            if (!helper.HasExited) helper.Kill();
            throw new IOException("Update helper did not become ready.");
        }
        catch
        {
            try { if (Directory.Exists(stage)) Directory.Delete(stage, true); } catch { }
            throw;
        }
    }
    private static void CopyRuntime(string source, string target)
    {
        foreach (string file in Directory.GetFiles(source))
        {
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) continue;
            string name = Path.GetFileName(file);
            if (UpdatePolicy.ShouldExcludeFromRuntimeCopy(name, false)) continue;
            File.Copy(file, Path.Combine(target, name));
        }
        foreach (string directory in Directory.GetDirectories(source))
        {
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) continue;
            string name = Path.GetFileName(directory);
            if (UpdatePolicy.ShouldExcludeFromRuntimeCopy(name, true)) continue;
            string destination = Path.Combine(target, name); Directory.CreateDirectory(destination); CopyRuntime(directory, destination);
        }
    }
    internal static async Task<int> ApplyAsync(string ticketPath)
    {
        UpdateTicket? ticket = null; bool parentExited = false;
        try
        {
            ticketPath = Path.GetFullPath(ticketPath);
            if (!string.Equals(Path.GetDirectoryName(ticketPath), Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), StringComparison.OrdinalIgnoreCase)) throw new IOException("Invalid helper ticket.");
            ticket = JsonSerializer.Deserialize<UpdateTicket>(File.ReadAllText(ticketPath)) ?? throw new IOException("Missing update ticket.");
            if (Path.GetFileName(ticket.Application) != "CopilotPulse.exe" || !File.Exists(ticket.Application) || !Path.IsPathFullyQualified(ticket.Application)) throw new IOException("Invalid application path.");
            string updateRoot = Path.GetFullPath(UpdatePolicy.UpdateStagingRoot) + Path.DirectorySeparatorChar;
            string ext = Path.GetExtension(ticket.Installer);
            if (!Path.GetFullPath(ticket.Installer).StartsWith(updateRoot, StringComparison.OrdinalIgnoreCase) ||
                (!string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase) && !string.Equals(ext, ".zip", StringComparison.OrdinalIgnoreCase)))
                throw new IOException("Invalid installer path.");
            await UpdatePolicy.VerifyAsync(ticket.Installer, ticket.Digest, verifyAuthenticode: true, currentExecutablePath: ticket.Application);
            using (var parent = Process.GetProcessById(ticket.ParentId))
            {
                if (parent.StartTime.ToUniversalTime() != ticket.ParentStartedUtc || !string.Equals(parent.MainModule?.FileName, ticket.Application, StringComparison.OrdinalIgnoreCase)) throw new IOException("Parent process changed.");
                File.WriteAllText(ticketPath + ".ready", "ready");
                using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(2));
                await parent.WaitForExitAsync(timeout.Token);
                parentExited = true;
            }
            // Recheck immediately before execution, after the old client has released its files and locks.
            await UpdatePolicy.VerifyAsync(ticket.Installer, ticket.Digest, verifyAuthenticode: true, currentExecutablePath: ticket.Application);
            if (!Version.TryParse(ticket.ExpectedVersion, out var expected)) throw new IOException("Invalid expected version.");
            if (string.Equals(ext, ".zip", StringComparison.OrdinalIgnoreCase))
            {
                await ApplyZipAsync(ticket, ticketPath, expected);
            }
            else
            {
                var start = new ProcessStartInfo(ticket.Installer) { UseShellExecute = false, CreateNoWindow = true };
                foreach (string argument in new[] { "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/CLOSEAPPLICATIONS", "/NORESTARTAPPLICATIONS", "/DIR=" + Path.GetDirectoryName(ticket.Application), "/LOG=" + ticketPath + ".setup.log" }) start.ArgumentList.Add(argument);
                using var setup = Process.Start(start) ?? throw new IOException("Installer unavailable.");
                // Never kill a running installer or launch a client while files are being replaced.
                await setup.WaitForExitAsync();
                if (setup.ExitCode != 0) throw new IOException("Installer exited with code " + setup.ExitCode);
                if (!UpdatePolicy.InstalledVersionMatches(ticket.Application, expected))
                    throw new IOException("Installed version does not match the requested release.");
                File.WriteAllText(ticketPath + ".installed-version", expected.ToString());
                File.WriteAllText(ticketPath + ".result", "setup-exit=0");
            }
            Restart(ticket.Application, ticket.RestartArguments);
            return 0;
        }
        catch (Exception exception)
        {
            try { File.WriteAllText(ticketPath + ".result", "update-failed=" + exception.GetType().Name); } catch { }
            if (parentExited && ticket != null)
            {
                try { Restart(ticket.Application, ticket.RestartArguments); } catch { }
                if (ticket.RestartArguments.Length == 0) System.Windows.MessageBox.Show(
                    UiText.T("更新未完成：安装失败或安装后的版本不匹配。客户端已重新打开，请重试在线更新。", "Update did not complete: setup failed or the installed version did not match. The client has reopened; please retry."), "Copilot Pulse");
            }
            return 1;
        }
    }
    private static async Task ApplyZipAsync(UpdateTicket ticket, string ticketPath, Version expected)
    {
        string extractDir = Path.Combine(Path.GetDirectoryName(ticketPath)!, "extracted");
        if (Directory.Exists(extractDir)) Directory.Delete(extractDir, true);
        UpdatePolicy.ExtractZipSafely(ticket.Installer, extractDir);

        string sourceRoot = extractDir;
        string extractedExe = Path.Combine(sourceRoot, "CopilotPulse.exe");
        if (!File.Exists(extractedExe))
        {
            string[] subdirs = Directory.GetDirectories(extractDir);
            if (subdirs.Length == 1 && File.Exists(Path.Combine(subdirs[0], "CopilotPulse.exe")))
            {
                sourceRoot = subdirs[0];
                extractedExe = Path.Combine(sourceRoot, "CopilotPulse.exe");
            }
        }
        if (!File.Exists(extractedExe)) throw new IOException("Extracted package missing CopilotPulse.exe.");

        if (OperatingSystem.IsWindows())
        {
            AuthenticodePolicy.EnsureUpdateSignatureCompatible(
                AuthenticodePolicy.Inspect(ticket.Application),
                AuthenticodePolicy.Inspect(extractedExe));
        }
        if (!UpdatePolicy.InstalledVersionMatches(extractedExe, expected))
            throw new IOException("Extracted package version does not match the requested release.");

        string appDir = Path.GetDirectoryName(ticket.Application)!;
        string backupDir = Path.Combine(Path.GetDirectoryName(ticketPath)!, "backup");
        if (Directory.Exists(backupDir)) Directory.Delete(backupDir, true);
        Directory.CreateDirectory(backupDir);
        try
        {
            await Task.Run(() => CopyExtractedDirectoryWithBackup(sourceRoot, appDir, backupDir));
            if (!UpdatePolicy.InstalledVersionMatches(ticket.Application, expected))
                throw new IOException("Installed version does not match the requested release.");
        }
        catch
        {
            try { RestoreBackupDirectory(backupDir, appDir); } catch { }
            throw;
        }
        File.WriteAllText(ticketPath + ".installed-version", expected.ToString());
        File.WriteAllText(ticketPath + ".result", "zip-apply=0");
    }

    private static void CopyExtractedDirectoryWithBackup(string source, string target, string backup)
    {
        Directory.CreateDirectory(target);
        Directory.CreateDirectory(backup);
        foreach (string file in Directory.GetFiles(source))
        {
            string name = Path.GetFileName(file);
            if (UpdatePolicy.ShouldExcludeFromRuntimeCopy(name, false)) continue;
            string dest = Path.Combine(target, name);
            string backupFile = Path.Combine(backup, name);
            if (File.Exists(dest) && !File.Exists(backupFile))
                File.Copy(dest, backupFile, overwrite: true);
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    File.Copy(file, dest, overwrite: true);
                    break;
                }
                catch (Exception e) when ((e is IOException or UnauthorizedAccessException) && attempt < 5)
                {
                    System.Threading.Thread.Sleep(100);
                }
            }
        }
        foreach (string directory in Directory.GetDirectories(source))
        {
            string name = Path.GetFileName(directory);
            if (UpdatePolicy.ShouldExcludeFromRuntimeCopy(name, true)) continue;
            CopyExtractedDirectoryWithBackup(directory, Path.Combine(target, name), Path.Combine(backup, name));
        }
    }

    private static void RestoreBackupDirectory(string backup, string target)
    {
        if (!Directory.Exists(backup)) return;
        foreach (string file in Directory.GetFiles(backup))
        {
            string dest = Path.Combine(target, Path.GetFileName(file));
            for (int attempt = 0; ; attempt++)
            {
                try { File.Copy(file, dest, overwrite: true); break; }
                catch (Exception e) when ((e is IOException or UnauthorizedAccessException) && attempt < 3) { System.Threading.Thread.Sleep(100); }
            }
        }
        foreach (string dir in Directory.GetDirectories(backup))
            RestoreBackupDirectory(dir, Path.Combine(target, Path.GetFileName(dir)));
    }

    private static void Restart(string path, string[] arguments)
    {
        var start = new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)! };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        Process.Start(start);
    }
}
