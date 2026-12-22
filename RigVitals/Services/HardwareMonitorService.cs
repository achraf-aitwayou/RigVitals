using System.Diagnostics;
using LibreHardwareMonitor.Hardware;
using RigVitals.Models;

namespace RigVitals.Services;

/// <summary>
/// Wraps <see cref="Computer"/> from LibreHardwareMonitorLib 0.9.6 and polls sensors on a
/// background task. READ-ONLY by design: only <c>sensor.Value</c> is ever read; control,
/// clock, voltage and fan write APIs are never touched.
/// </summary>
public sealed class HardwareMonitorService : IDisposable
{
    private const string PawnIoInstallHint =
        "No CPU/motherboard temperature sensors detected. The PawnIO driver is required for " +
        "full sensor coverage. Install it with:  winget install -e --id namazso.PawnIO";

    private readonly object _gate = new();
    private readonly Dictionary<string, SensorStats> _sensors = new(StringComparer.Ordinal);
    private readonly Dictionary<int, Process> _processCache = new();
    private readonly Dictionary<int, (TimeSpan Total, DateTime Wall)> _processCpuSamples = new();
    private readonly Dictionary<int, ProcessRow> _processRows = new();

    private Computer? _computer;
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private volatile int _intervalMs = 1000;
    private int _pollCount;
    private int _consecutiveFailures;

    /// <summary>Raised on the polling thread for every completed poll.</summary>
    public event Action<MonitorSnapshot>? SnapshotReady;

    /// <summary>Raised on the polling thread when the hardware backend fails repeatedly.</summary>
    public event Action<string>? FatalError;

    public bool IsRunning => _loopTask is { IsCompleted: false };

    public int IntervalMs => _intervalMs;

    public void SetInterval(int milliseconds)
    {
        if (milliseconds is < 200 or > 60_000)
            throw new ArgumentOutOfRangeException(nameof(milliseconds), "Interval must be between 200 and 60000 ms.");
        _intervalMs = milliseconds;
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_loopTask != null)
                return;
            _cts = new CancellationTokenSource();
            _loopTask = Task.Run(() => PollLoopAsync(_cts.Token), CancellationToken.None);
        }
    }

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
            // Task.Delay cancellation surfaces here; harmless.
        }
        finally
        {
            cts?.Dispose();
        }
    }

    private async Task PollLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            MonitorSnapshot? snapshot = null;
            try
            {
                snapshot = TakeSnapshot();
                _consecutiveFailures = 0;
            }
            catch (Exception ex)
            {
                _consecutiveFailures++;
                if (_consecutiveFailures >= 3)
                {
                    SafeInvoke(FatalError, ex.Message);
                    break;
                }
            }

            if (snapshot != null)
                SafeInvoke(SnapshotReady, snapshot);

            // Sleep in short slices so interval changes take effect quickly.
            int remaining = _intervalMs;
            while (remaining > 0 && !ct.IsCancellationRequested)
            {
                int slice = Math.Min(100, remaining);
                try
                {
                    await Task.Delay(slice, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                remaining -= slice;
            }
        }
    }

    private static void SafeInvoke<T>(Action<T>? handler, T payload)
    {
        try
        {
            handler?.Invoke(payload);
        }
        catch
        {
            // A faulty UI subscriber must not kill the polling loop.
        }
    }

    private MonitorSnapshot TakeSnapshot()
    {
        EnsureComputerOpen();

        var sensors = new List<SensorStats>(64);
        if (_computer != null)
        {
            foreach (IHardware hardware in _computer.Hardware)
            {
                try
                {
                    hardware.Update();
                    CollectSensors(hardware, sensors);
                    foreach (IHardware sub in hardware.SubHardware)
                    {
                        sub.Update();
                        CollectSensors(sub, sensors);
                    }
                }
                catch
                {
                    // Individual hardware can fail (driver quirks); skip it this poll.
                }
            }
        }

        var processes = SampleProcesses();
        _pollCount++;
        bool driverIssue = _pollCount >= 3 && !sensors.Any(s => s.SensorType == SensorType.Temperature && s.HasValue);
        (double? usedBytes, double? totalBytes) memory = QueryMemoryStatus();

        return new MonitorSnapshot(
            DateTime.UtcNow,
            sensors,
            processes,
            driverIssue,
            driverIssue ? PawnIoInstallHint : null,
            memory.usedBytes,
            memory.totalBytes);
    }

    private void EnsureComputerOpen()
    {
        if (_computer != null)
            return;

        var computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true,
            IsNetworkEnabled = true,
            IsStorageEnabled = true,
            IsControllerEnabled = true,
        };
        computer.Open(); // Throws if the backend cannot be initialized at all.
        _computer = computer;
    }

    private void CollectSensors(IHardware hardware, List<SensorStats> sink)
    {
        foreach (ISensor sensor in hardware.Sensors)
        {
            // Control sensors are write-capable parameters — we never display or touch them.
            if (sensor.SensorType == SensorType.Control || sensor.IsDefaultHidden)
                continue;

            string key = $"{hardware.Identifier}|{sensor.SensorType}|{sensor.Index}";
            lock (_gate)
            {
                if (!_sensors.TryGetValue(key, out SensorStats? stats))
                {
                    stats = new SensorStats(
                        key,
                        sensor.Name,
                        hardware.Name,
                        hardware.HardwareType,
                        sensor.SensorType);
                    _sensors[key] = stats;
                }
                stats.Update(sensor.Value);
                sink.Add(stats);
            }
        }
    }

    private List<ProcessRow> SampleProcesses()
    {
        var result = new List<ProcessRow>(256);
        DateTime now = DateTime.UtcNow;
        int processorCount = Math.Max(1, Environment.ProcessorCount);

        Process[] processes;
        try
        {
            processes = Process.GetProcesses();
        }
        catch
        {
            return result;
        }

        var seen = new HashSet<int>();
        foreach (Process process in processes)
        {
            try
            {
                int pid = process.Id;
                seen.Add(pid);

                bool isNew = !_processCache.ContainsKey(pid);
                if (isNew)
                {
                    _processCache[pid] = process;
                }
                else
                {
                    try
                    {
                        if (_processCache[pid].HasExited)
                        {
                            _processCache[pid].Dispose();
                            _processCache[pid] = process;
                            isNew = true;
                        }
                    }
                    catch
                    {
                        isNew = true;
                    }
                }

                ProcessRow row = GetOrCreateRow(pid, process);
                if (isNew)
                {
                    _processCpuSamples.Remove(pid);
                    row.CpuPercent = 0;
                }
                else
                {
                    try
                    {
                        TimeSpan totalCpu = process.TotalProcessorTime;
                        if (_processCpuSamples.TryGetValue(pid, out var previous))
                        {
                            TimeSpan cpuDelta = totalCpu - previous.Total;
                            double wallSeconds = (now - previous.Wall).TotalSeconds;
                            if (wallSeconds > 0 && cpuDelta > TimeSpan.Zero)
                            {
                                double percent = cpuDelta.TotalSeconds / wallSeconds / processorCount * 100.0;
                                row.CpuPercent = Math.Clamp(percent, 0, 100);
                            }
                        }
                        _processCpuSamples[pid] = (totalCpu, now);
                    }
                    catch
                    {
                        // Process exited between enumeration and query.
                    }
                }

                row.MemoryMb = SafeWorkingSetMb(process);
                result.Add(row);
            }
            catch
            {
                // Access denied or process vanished — skip this one.
            }
        }

        // Drop cached rows for processes that disappeared.
        var dead = new List<int>();
        foreach (KeyValuePair<int, ProcessRow> pair in _processRows)
        {
            if (!seen.Contains(pair.Key))
                dead.Add(pair.Key);
        }
        foreach (int pid in dead)
        {
            _processRows.Remove(pid);
            _processCpuSamples.Remove(pid);
            if (_processCache.Remove(pid, out Process? gone))
                gone.Dispose();
        }

        return result;
    }

    private ProcessRow GetOrCreateRow(int pid, Process process)
    {
        if (!_processRows.TryGetValue(pid, out ProcessRow? row))
        {
            row = new ProcessRow(pid, SafeProcessName(process));
            _processRows[pid] = row;
        }
        return row;
    }

    private static string SafeProcessName(Process process)
    {
        try
        {
            return process.ProcessName;
        }
        catch
        {
            return "<unknown>";
        }
    }

    private static double SafeWorkingSetMb(Process process)
    {
        try
        {
            return process.WorkingSet64 / 1024.0 / 1024.0;
        }
        catch
        {
            return 0;
        }
    }

    private static (double? usedBytes, double? totalBytes) QueryMemoryStatus()
    {
        try
        {
            var status = new NativeMethods.MEMORYSTATUSEX();
            if (NativeMethods.GlobalMemoryStatusEx(ref status))
                return ((double)(status.ullTotalPhys - status.ullAvailPhys), (double)status.ullTotalPhys);
        }
        catch
        {
            // Fall through to nulls.
        }
        return (null, null);
    }

    public void Dispose()
    {
        Stop();
        lock (_gate)
        {
            foreach (Process process in _processCache.Values)
                process.Dispose();
            _processCache.Clear();
            _processCpuSamples.Clear();
            _processRows.Clear();
            _computer?.Close();
            _computer = null;
        }
    }
}