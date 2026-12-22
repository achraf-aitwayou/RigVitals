namespace RigVitals.Models;

/// <summary>
/// Pure decision logic for automatic FPS target tracking: which foreground
/// processes are worth tracing and which are noise (shell, desktop manager,
/// our own process). No Win32 or WPF dependencies — unit-testable in isolation.
/// </summary>
public static class FpsTrackingPolicy
{
    /// <summary>
    /// Process names (with or without the ".exe" suffix, case-insensitive) that
    /// are never tracked as FPS targets. These are shell/desktop processes whose
    /// "FPS" is meaningless or whose windows flicker during alt-tab.
    /// </summary>
    private static readonly HashSet<string> IgnoredProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer",
        "dwm",
        "searchhost",
        "startmenuexperiencehost",
        "shellexperiencehost",
        "applicationframehost",
        "taskmgr",
        "lockapp",
    };

    /// <summary>
    /// Normalizes a process name for comparison: trims whitespace and removes a
    /// trailing ".exe" suffix (case-insensitive). Never returns null.
    /// </summary>
    public static string Normalize(string? processName)
    {
        string name = (processName ?? string.Empty).Trim();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name = name.Substring(0, name.Length - 4);
        return name;
    }

    /// <summary>True when the named process is a shell/noise process that should never be an FPS target.</summary>
    public static bool IsIgnored(string? processName) => IgnoredProcesses.Contains(Normalize(processName));

    /// <summary>
    /// True when the foreground process identified by <paramref name="pid"/> should
    /// become the FPS target: not the null PID, not our own process, and not an
    /// ignored shell process.
    /// </summary>
    public static bool ShouldTrack(uint pid, uint ownPid, string? processName)
        => pid != 0 && pid != ownPid && !IsIgnored(processName);
}