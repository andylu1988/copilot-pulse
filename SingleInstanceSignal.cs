using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;

namespace CopilotPulse;

internal sealed class SingleInstanceGuard : IDisposable
{
    private const string MutexBaseName = "Local\\CopilotPulse";
    private const string ActivationEventName = "Local\\CopilotPulse.Activate";

    private readonly Mutex mutex;
    private FileStream? storageLock;
    private EventWaitHandle? activationEvent;
    private RegisteredWaitHandle? waitRegistration;

    private SingleInstanceGuard(Mutex mutex, FileStream? storageLock, EventWaitHandle? activationEvent)
    {
        this.mutex = mutex;
        this.storageLock = storageLock;
        this.activationEvent = activationEvent;
    }

    internal static bool TryAcquire(bool isolated, string? lockDirectory, [NotNullWhen(true)] out SingleInstanceGuard? guard)
    {
        guard = null;
        string mutexName = MutexBaseName + (isolated ? ".Test." + Environment.ProcessId : "");
        var mutex = new Mutex(true, mutexName, out bool first);
        if (!first)
        {
            mutex.Dispose();
            return false;
        }

        FileStream? storageLock = null;
        if (!string.IsNullOrWhiteSpace(lockDirectory))
        {
            try
            {
                Directory.CreateDirectory(lockDirectory);
                // A shared-directory lock also protects against per-launch named-object virtualization.
                storageLock = new FileStream(Path.Combine(lockDirectory, "instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                mutex.ReleaseMutex();
                mutex.Dispose();
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                mutex.ReleaseMutex();
                mutex.Dispose();
                return false;
            }
        }

        EventWaitHandle? activationEvent = null;
        if (!isolated && OperatingSystem.IsWindows())
        {
            try
            {
                activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivationEventName);
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
            catch (PlatformNotSupportedException) { }
        }

        guard = new SingleInstanceGuard(mutex, storageLock, activationEvent);
        return true;
    }

    internal static bool TrySignalExistingInstance()
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            if (!EventWaitHandle.TryOpenExisting(ActivationEventName, out var existing)) return false;
            using (existing)
            {
                return existing.Set();
            }
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
        catch (PlatformNotSupportedException) { return false; }
    }

    internal void ListenForActivation(Action onActivate)
    {
        if (activationEvent == null || waitRegistration != null) return;
        waitRegistration = ThreadPool.RegisterWaitForSingleObject(
            activationEvent,
            (_, timedOut) => { if (!timedOut) onActivate(); },
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
    }

    public void Dispose()
    {
        waitRegistration?.Unregister(null);
        waitRegistration = null;
        activationEvent?.Dispose();
        activationEvent = null;
        storageLock?.Dispose();
        storageLock = null;
        try { mutex.ReleaseMutex(); } catch (ApplicationException) { }
        mutex.Dispose();
    }
}
