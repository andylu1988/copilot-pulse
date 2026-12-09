using System;

namespace CopilotPulse;

internal sealed class WebViewRecoveryPolicy
{
    internal const int MaxAutoRecoveries = 5;
    internal static readonly int[] BackoffSeconds = { 15, 30, 60, 120, 240 };

    internal bool RuntimeMissing { get; private set; }
    internal int ConsecutiveFailures { get; private set; }
    internal DateTimeOffset? LastFailureUtc { get; private set; }
    internal DateTimeOffset? NextRecoveryUtc { get; private set; }
    internal bool AutoRecoveryExhausted => ConsecutiveFailures >= MaxAutoRecoveries;

    internal void RecordRuntimeMissing()
    {
        RuntimeMissing = true;
        NextRecoveryUtc = null;
    }

    internal bool RecordProcessFailure(DateTimeOffset now)
    {
        var utc = now.ToUniversalTime();
        ConsecutiveFailures++;
        LastFailureUtc = utc;
        if (ConsecutiveFailures >= MaxAutoRecoveries)
        {
            NextRecoveryUtc = null;
            return true;
        }
        int delay = BackoffSeconds[Math.Min(ConsecutiveFailures - 1, BackoffSeconds.Length - 1)];
        NextRecoveryUtc = utc.AddSeconds(delay);
        return false;
    }

    internal bool CanAttemptRecovery(DateTimeOffset now, bool manual)
    {
        if (RuntimeMissing) return false;
        if (manual) return true;
        if (ConsecutiveFailures >= MaxAutoRecoveries) return false;
        if (!NextRecoveryUtc.HasValue) return true;
        var utc = now.ToUniversalTime();
        if (LastFailureUtc.HasValue && utc < LastFailureUtc.Value) return true;
        return utc >= NextRecoveryUtc.Value;
    }

    internal void ResetForManualRetry()
    {
        if (RuntimeMissing) return;
        ConsecutiveFailures = 0;
        LastFailureUtc = null;
        NextRecoveryUtc = null;
    }

    internal void RecordHealthy()
    {
        RuntimeMissing = false;
        ConsecutiveFailures = 0;
        LastFailureUtc = null;
        NextRecoveryUtc = null;
    }
}
