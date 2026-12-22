using PresentMonFps;

namespace RigVitals.Services;

/// <summary>
/// Wraps PresentMonFps 2.0.6 (PresentMon-ETW) to measure the FPS of a target game
/// process. READ-ONLY by design: ETW tracing observes DWM present events; it never
/// injects into, hooks or writes to the target process, so it is anti-cheat safe.
/// Mirrors the shape of <see cref="HardwareMonitorService"/> (gate lock, volatile
/// state, SnapshotReady-style events, IsRunning, IDisposable).
/// </summary>
public sealed class FpsMonitorService : IDisposable
{
    private readonly object _gate = new();
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private volatile int _periodMs = 1000;
    private uint _targetPid;
    private string _targetName = string.Empty;

    /// <summary>Raised on the PresentMon callback thread for every FPS sample.</summary>
    public event Action<double>? FpsReady;

    /// <summary>Raised when monitoring cannot start or stops unexpectedly.</summary>
    public event Action<string>? FatalError;

    /// <summary>True while a trace loop is alive.</summary>
    public bool IsRunning => _loopTask is { IsCompleted: false };

    /// <summary>PID of the process currently being traced (0 when idle).</summary>
    public uint TargetPid => _targetPid;

    /// <summary>Executable name (with .exe) of the process currently being traced.</summary>
    public string TargetName => _targetName;

    /// <summary>Sampling period in milliseconds (100–10000).</summary>
    public int PeriodMs => _periodMs;

    /// <summary>
    /// Sets the sampling period. Takes effect on the next <see cref="Start"/>;
    /// changing it while running does not restart the current trace.
    /// </summary>
    public void SetPeriod(int milliseconds)
    {
        if (milliseconds is < 100 or > 10_000)
            throw new ArgumentOutOfRangeException(nameof(milliseconds), "Period must be between 100 and 10000 ms.");
        _periodMs = milliseconds;
    }

    /// <summary>
    /// Starts tracing the named process. No-op if already running.
    /// Pre-flight checks (ETW availability, elevation, process existence) surface
    /// via <see cref="FatalError"/> rather than exceptions.
    /// </summary>
    /// <param name="processName">
    /// Bare executable name, with or without the ".exe" suffix (case-insensitive).
    /// </param>
    public void Start(string processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
            throw new ArgumentException("Process name must not be empty.", nameof(processName));

        // PresentMonFps expects the bare executable name including the .exe suffix.
        string exeName = processName.Trim();
        if (!exeName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            exeName += ".exe";

        if (!FpsInspector.IsAvailable)
        {
            SafeInvoke(FatalError, "PresentMon-ETW is not available on this system. FPS monitoring is disabled.");
            return;
        }

        if (!FpsInspector.IsRunAsAdmin())
        {
            SafeInvoke(FatalError, "FPS monitoring requires elevation. Restart RigVitals as administrator.");
            return;
        }

        uint pid = FpsInspector.GetProcessIdByName(exeName);
        if (pid == 0)
        {
            SafeInvoke(FatalError, $"Process '{exeName}' was not found. Start the game first, then try again.");
            return;
        }

        lock (_gate)
        {
            if (_loopTask != null)
                return;

            _targetPid = pid;
            _targetName = exeName;
            _cts = new CancellationTokenSource();
            _loopTask = Task.Run(() => TraceLoopAsync(_cts.Token), CancellationToken.None);
        }
    }

    /// <summary>Stops the current trace (if any) and tears down the ETW session.</summary>
    public void Stop()
    {
        Task? task;
        CancellationTokenSource? cts;
        lock (_gate)
        {
            task = _loopTask;
            cts = _cts;
            _loopTask = null;
            _cts = null;
        }

        cts?.Cancel();
        try
        {
            task?.Wait(TimeSpan.FromSeconds(3));
        }
        catch (AggregateException)
        {
            // Cancellation surfaces here; harmless.
        }
        finally
        {
            cts?.Dispose();
        }

        try
        {
            FpsInspector.StopTraceSession();
        }
        catch
        {
            // Best-effort cleanup; the session may already be gone.
        }
    }

    public void Dispose() => Stop();

    private async Task TraceLoopAsync(CancellationToken ct)
    {
        var request = new FpsRequest(_targetPid) { PeriodMillisecond = _periodMs };
        try
        {
            await FpsInspector.StartForeverAsync(request, OnFpsResult, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Normal stop via Stop()/Dispose().
        }
        catch (FpsInspectorException ex)
        {
            SafeInvoke(FatalError, $"PresentMon trace failed (exit code {ex.ExitCode}): {ex.Message}");
        }
        catch (Exception ex)
        {
            SafeInvoke(FatalError, $"PresentMon trace failed: {ex.Message}");
        }
    }

    private void OnFpsResult(FpsResult result)
    {
        if (result.IsCanceled)
        {
            // PresentMon cancelled the trace (target exited or session stopped).
            _cts?.Cancel();
            return;
        }

        SafeInvoke(FpsReady, result.Fps);
    }

    private static void SafeInvoke(Action<string>? handler, string message)
    {
        try { handler?.Invoke(message); }
        catch { /* A faulty subscriber must not kill the trace loop. */ }
    }

    private static void SafeInvoke(Action<double>? handler, double value)
    {
        try { handler?.Invoke(value); }
        catch { /* A faulty subscriber must not kill the trace loop. */ }
    }
}