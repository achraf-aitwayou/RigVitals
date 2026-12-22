using LibreHardwareMonitor.Hardware;

namespace RigVitals.Models;

/// <summary>Severity levels used for color-coding temperatures and loads.</summary>
public enum ThermalLevel
{
    Unknown = 0,
    Normal = 1,
    Warm = 2,
    Hot = 3,
    Critical = 4,
}

/// <summary>
/// Pure classification logic mapping sensor values to severity levels.
/// Thresholds are deliberately conservative and documented here:
///   Temperature (°C): Normal &lt; 70, Warm &lt; 85, Hot &lt; 95, Critical ≥ 95
///   Load (%):         Normal &lt; 60, Warm &lt; 85, Hot &lt; 95, Critical ≥ 95
/// </summary>
public static class ThermalStatus
{
    public const double TemperatureWarmThreshold = 70.0;
    public const double TemperatureHotThreshold = 85.0;
    public const double TemperatureCriticalThreshold = 95.0;

    public const double LoadWarmThreshold = 60.0;
    public const double LoadHotThreshold = 85.0;
    public const double LoadCriticalThreshold = 95.0;

    public static ThermalLevel ClassifyTemperature(double? celsius)
    {
        if (celsius is null || double.IsNaN(celsius.Value))
            return ThermalLevel.Unknown;
        double v = celsius.Value;
        if (v < TemperatureWarmThreshold) return ThermalLevel.Normal;
        if (v < TemperatureHotThreshold) return ThermalLevel.Warm;
        if (v < TemperatureCriticalThreshold) return ThermalLevel.Hot;
        return ThermalLevel.Critical;
    }

    public static ThermalLevel ClassifyLoad(double? percent)
    {
        if (percent is null || double.IsNaN(percent.Value))
            return ThermalLevel.Unknown;
        double v = percent.Value;
        if (v < LoadWarmThreshold) return ThermalLevel.Normal;
        if (v < LoadHotThreshold) return ThermalLevel.Warm;
        if (v < LoadHotThreshold + 10.0) return ThermalLevel.Hot; // 85..95
        return ThermalLevel.Critical; // >= 95
    }

    /// <summary>Classifies any sensor; only Temperature and Load have meaningful levels.</summary>
    public static ThermalLevel Classify(SensorType sensorType, double? value) => sensorType switch
    {
        SensorType.Temperature => ClassifyTemperature(value),
        SensorType.Load => ClassifyLoad(value),
        _ => ThermalLevel.Unknown,
    };
}