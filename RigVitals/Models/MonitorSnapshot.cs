namespace RigVitals.Models;

/// <summary>
/// Immutable point-in-time snapshot produced by <see cref="Services.HardwareMonitorService"/>
/// on the polling thread and consumed by the UI thread.
/// </summary>
/// <param name="TimestampUtc">UTC time the snapshot was taken.</param>
/// <param name="Sensors">Stable <see cref="SensorStats"/> instances (same objects across polls).</param>
/// <param name="Processes">Process rows for this poll.</param>
/// <param name="DriverIssue">True when sensor coverage looks incomplete (e.g. PawnIO missing).</param>
/// <param name="DriverIssueMessage">Human-readable explanation when <paramref name="DriverIssue"/> is true.</param>
/// <param name="MemoryUsedBytes">Bytes in use per the OS (GlobalMemoryStatusEx), null if unavailable.</param>
/// <param name="MemoryTotalBytes">Total physical bytes per the OS, null if unavailable.</param>
public sealed record MonitorSnapshot(
    DateTime TimestampUtc,
    IReadOnlyList<SensorStats> Sensors,
    IReadOnlyList<ProcessRow> Processes,
    bool DriverIssue,
    string? DriverIssueMessage,
    double? MemoryUsedBytes,
    double? MemoryTotalBytes);