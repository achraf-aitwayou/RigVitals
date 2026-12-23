namespace RigVitals.Models;

/// <summary>
/// Persisted, session-surviving app settings: sensor poll interval, FPS sample
/// period, overlay corner, foreground auto-tracking, and start-minimized-to-tray.
/// Owned by <see cref="Services.GeneralSettingsService"/>, which persists it to
/// %LocalAppData%\RigVitals\general.json.
/// </summary>
public sealed class AppGeneralSettings
{
    /// <summary>Sensor poll interval bounds — must match HardwareMonitorService.SetInterval.</summary>
    public const int MinPollIntervalMs = 200;
    public const int MaxPollIntervalMs = 60000;

    /// <summary>FPS sample period bounds — must match FpsMonitorService.SetPeriod.</summary>
    public const int MinFpsPeriodMs = 100;
    public const int MaxFpsPeriodMs = 10000;

    /// <summary>Sensor polling interval in milliseconds (200–60000).</summary>
    public int PollIntervalMs { get; set; } = 1000;

    /// <summary>FPS sampling period in milliseconds (100–10000).</summary>
    public int FpsPeriodMs { get; set; } = 1000;

    /// <summary>Screen corner the click-through overlay HUD docks to.</summary>
    public OverlayCorner OverlayCorner { get; set; } = OverlayCorner.TopRight;

    /// <summary>When true, FPS monitoring follows the foreground window.</summary>
    public bool AutoTrackForeground { get; set; } = true;

    /// <summary>When true, the app starts minimized to the tray icon on launch.</summary>
    public bool StartMinimizedToTray { get; set; }

    public AppGeneralSettings Clone() => (AppGeneralSettings)MemberwiseClone();
}