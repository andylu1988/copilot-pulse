using System;
using System.IO;

namespace CopilotPulse;

public static class ErrorLogPolicy
{
    public static string Format(string source, Exception exception, DateTimeOffset timestamp)
    {
        // Never log exception messages or inner messages because WebView/OAuth exceptions may embed URLs or account details.
        return $"{timestamp:O} [{source}] {exception.GetType().Name} (0x{exception.HResult:X8})\n{exception.StackTrace}\n";
    }

    public static bool TryAppend(string directory, string source, Exception exception, DateTimeOffset? timestamp = null)
    {
        if (string.IsNullOrWhiteSpace(directory)) return false;
        try
        {
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, "errors.log"), Format(source, exception, timestamp ?? DateTimeOffset.Now));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }
}
