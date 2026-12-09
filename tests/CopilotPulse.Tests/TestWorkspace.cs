using System;
using System.Collections.Generic;
using System.IO;

namespace CopilotPulse.Tests;

internal sealed class TestWorkspace : IDisposable
{
    public string Root { get; }

    public TestWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "CopilotPulse.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string SubPath(params string[] parts)
    {
        var all = new string[parts.Length + 1];
        all[0] = Root;
        Array.Copy(parts, 0, all, 1, parts.Length);
        return Path.Combine(all);
    }

    public static Consumption Sample(DateTimeOffset time, decimal amount, bool ok = true, string login = "test-user") => new()
    {
        Ok = ok,
        FetchedAt = time,
        Total = amount,
        Accounts = new List<Account>
        {
            new() { Name = "Enterprise", Login = login, Cost = amount, Limit = 1000 }
        }
    };

    public static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")) &&
                File.Exists(Path.Combine(dir.FullName, "CopilotPulse.csproj")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Repository root could not be located from " + AppContext.BaseDirectory);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
