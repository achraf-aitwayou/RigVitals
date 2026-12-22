using System.Globalization;
using LibreHardwareMonitor.Hardware;

namespace RigVitals.Models;

/// <summary>
/// Formatting helpers for sensor values. All formatting is culture-invariant so the
/// UI and CSV logs are deterministic regardless of the OS display language.
/// </summary>
public static class SensorDisplay
{
    /// <summary>Shown whenever a sensor exists but reports no value (null/NaN).</summary>
    public const string NotExposedText = "Not exposed by driver";

    /// <summary>
    /// Formats a nullable sensor value with its unit, or the fallback text when the
    /// driver does not expose a value.
    /// </summary>
    public static string Format(double? value, string unit)
    {
        if (value is null || double.IsNaN(value.Value))
            return NotExposedText;
        string number = value.Value.ToString("F1", CultureInfo.InvariantCulture);
        return string.IsNullOrEmpty(unit) ? number : number + " " + unit;
    }

    /// <summary>
    /// Formats the numeric portion of a value (culture-invariant, one decimal), or
    /// the fallback text when the driver does not expose a value.
    /// </summary>
    public static string FormatNumber(double? value)
    {
        if (value is null || double.IsNaN(value.Value))
            return NotExposedText;
        return value.Value.ToString("F1", CultureInfo.InvariantCulture);
    }

    /// <summary>Convenience overload for the "not exposed" case.</summary>
    public static string FormatMissing(string unit) => NotExposedText;

    /// <summary>Maps an LHM <see cref="SensorType"/> to a display unit string.</summary>
    public static string UnitFor(SensorType sensorType) => sensorType switch
    {
        SensorType.Temperature => "°C",
        SensorType.Load => "%",
        SensorType.Level => "%",
        SensorType.Clock => "MHz",
        SensorType.Frequency => "MHz",
        SensorType.Power => "W",
        SensorType.Voltage => "V",
        SensorType.Current => "A",
        SensorType.Fan => "RPM",
        SensorType.Throughput => "B/s",
        SensorType.Data => "GB",
        SensorType.SmallData => "MB",
        SensorType.Humidity => "%",
        SensorType.Noise => "dB(A)",
        _ => string.Empty,
    };
}