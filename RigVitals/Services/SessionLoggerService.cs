using System.Globalization;
using System.IO;
using System.Text;
using RigVitals.Models;

namespace RigVitals.Services;

/// <summary>
/// Opt-in CSV session logger. The ONLY component in RigVitals that writes to disk, and it
/// writes exclusively under <c>logs\</c> next to the executable. All formatting is
/// culture-invariant so logs are deterministic on any OS language.
/// </summary>
public sealed class SessionLoggerService : IDisposable
{
    private StreamWriter? _writer;

    public string? CurrentPath { get; private set; }

    public bool IsLogging => _writer != null;

    /// <summary>Raised when a write fails; logging is then stopped automatically.</summary>
    public event Action<string>? LogError;

    public void Start()
    {
        if (_writer != null)
            return;

        string directory = Path.Combine(AppContext.BaseDirectory, "logs");
        Directory.CreateDirectory(directory);
        string fileName = "rigvitals_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".csv";
        string path = Path.Combine(directory, fileName);

        var writer = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true))
        {
            AutoFlush = true,
        };
        writer.WriteLine(HeaderRow);
        _writer = writer;
        CurrentPath = path;
    }

    public void Stop()
    {
        if (_writer == null)
            return;
        try
        {
            _writer.Flush();
            _writer.Dispose();
        }
        catch
        {
            // Best effort.
        }
        _writer = null;
        CurrentPath = null;
    }

    /// <summary>Appends one row per sensor that has a value. No-op when not logging.</summary>
    public void Log(MonitorSnapshot snapshot)
    {
        StreamWriter? writer = _writer;
        if (writer == null)
            return;

        try
        {
            string timestamp = snapshot.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
            foreach (SensorStats sensor in snapshot.Sensors)
            {
                writer.WriteLine(FormatRow(
                    timestamp,
                    sensor.HardwareName,
                    sensor.Name,
                    sensor.SensorType.ToString(),
                    sensor.Current,
                    sensor.Unit));
            }
        }
        catch (IOException ex)
        {
            Stop();
            LogError?.Invoke(ex.Message);
        }
    }

    /// <summary>CSV header written once at the top of every session file.</summary>
    public const string HeaderRow = "timestamp_utc,hardware,sensor,sensor_type,value,unit";

    /// <summary>
    /// Formats one CSV row. Pure and culture-invariant (unit-tested in CsvLogTests):
    /// values use "R" round-trip formatting, empty when the sensor has no value, and
    /// fields containing commas/quotes are RFC-4180 escaped.
    /// </summary>
    public static string FormatRow(
        string timestampUtc,
        string hardware,
        string sensor,
        string sensorType,
        double? value,
        string unit)
    {
        string valueText = value.HasValue && !double.IsNaN(value.Value)
            ? value.Value.ToString("R", CultureInfo.InvariantCulture)
            : string.Empty;

        return string.Join(',',
            Escape(timestampUtc),
            Escape(hardware),
            Escape(sensor),
            Escape(sensorType),
            valueText,
            Escape(unit));
    }

    private static string Escape(string field)
    {
        if (field.Contains(',') || field.Contains('"'))
            return "\"" + field.Replace("\"", "\"\"") + "\"";
        return field;
    }

    public void Dispose() => Stop();
}