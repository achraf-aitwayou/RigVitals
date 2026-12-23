using System.ComponentModel;
using System.Runtime.CompilerServices;
using LibreHardwareMonitor.Hardware;

namespace RigVitals.Models;

/// <summary>
/// Rolling statistics (current / min / max / average) for one hardware sensor.
/// Implements <see cref="INotifyPropertyChanged"/> so the WPF UI updates in place.
/// <see cref="Update"/> is called from the polling loop thread only.
/// </summary>
public sealed class SensorStats : INotifyPropertyChanged
{
    private readonly RollingWindow _window;
    private double? _current;
    private double? _min;
    private double? _max;
    private double? _avg;
    private int _sampleCount;

    public SensorStats(
        string id,
        string name,
        string hardwareName,
        HardwareType hardwareType,
        SensorType sensorType,
        int historyCapacity = 300)
    {
        Id = id;
        Name = name;
        HardwareName = hardwareName;
        HardwareType = hardwareType;
        SensorType = sensorType;
        Unit = SensorDisplay.UnitFor(sensorType);
        _window = new RollingWindow(historyCapacity);
    }

    /// <summary>Stable identity key: hardware identifier + sensor type + index.</summary>
    public string Id { get; }

    public string Name { get; }

    public string HardwareName { get; }

    public HardwareType HardwareType { get; }

    public SensorType SensorType { get; }

    /// <summary>Display unit (°C, %, MHz, W, V, A, RPM, B/s, …) or empty.</summary>
    public string Unit { get; }

    public double? Current
    {
        get => _current;
        private set => SetField(ref _current, value);
    }

    public double? Min
    {
        get => _min;
        private set => SetField(ref _min, value);
    }

    public double? Max
    {
        get => _max;
        private set => SetField(ref _max, value);
    }

    /// <summary>Average over the rolling window (last <c>historyCapacity</c> samples).</summary>
    public double? Avg
    {
        get => _avg;
        private set => SetField(ref _avg, value);
    }

    /// <summary>Total number of samples accepted since start/reset.</summary>
    public int SampleCount
    {
        get => _sampleCount;
        private set => SetField(ref _sampleCount, value);
    }

    public bool HasValue => _current.HasValue;

    /// <summary>Current value formatted for display, or the fallback text.</summary>
    public string DisplayCurrent => SensorDisplay.Format(_current, Unit);

    /// <summary>Session minimum formatted for display.</summary>
    public string DisplayMin => SensorDisplay.Format(_min, Unit);

    /// <summary>Session maximum formatted for display.</summary>
    public string DisplayMax => SensorDisplay.Format(_max, Unit);

    /// <summary>Rolling average formatted for display.</summary>
    public string DisplayAvg => SensorDisplay.Format(_avg, Unit);

    /// <summary>Thermal/load severity used for color coding in the UI.</summary>
    public ThermalLevel ThermalLevel => ThermalStatus.Classify(SensorType, _current);

    /// <summary>Numeric portion of the current value (no unit), or the fallback text.</summary>
    public string DisplayNumber => SensorDisplay.FormatNumber(_current);

    /// <summary>Unit string for the current value (e.g. "°C", "%", "MHz").</summary>
    public string DisplayUnit => Unit;

    /// <summary>Severity label used for the summary-card pill (Normal/Warm/Hot/Critical).</summary>
    public string DisplayLevel => ThermalLevel switch
    {
        ThermalLevel.Normal => "Normal",
        ThermalLevel.Warm => "Warm",
        ThermalLevel.Hot => "Hot",
        ThermalLevel.Critical => "Critical",
        _ => "—",
    };

    /// <summary>
    /// Records a new sample. NaN / null samples are treated as "not exposed" and
    /// clear <see cref="Current"/> (min/max/avg history is preserved).
    /// </summary>
    public void Update(double? value)
    {
        if (value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value))
        {
            double v = value.Value;
            Current = v;
            Min = Min.HasValue ? Math.Min(Min.Value, v) : v;
            Max = Max.HasValue ? Math.Max(Max.Value, v) : v;
            _window.Add(v);
            Avg = _window.Average;
            SampleCount = _sampleCount + 1;
            RaiseDisplayProperties();
        }
        else
        {
            Current = null;
            RaiseDisplayProperties();
        }
    }

    /// <summary>Clears all statistics (used by a future "reset session" action).</summary>
    public void Reset()
    {
        _window.Clear();
        Current = null;
        Min = null;
        Max = null;
        Avg = null;
        SampleCount = 0;
        RaiseDisplayProperties();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void RaiseDisplayProperties()
    {
        OnPropertyChanged(nameof(DisplayCurrent));
        OnPropertyChanged(nameof(DisplayMin));
        OnPropertyChanged(nameof(DisplayMax));
        OnPropertyChanged(nameof(DisplayAvg));
        OnPropertyChanged(nameof(HasValue));
        OnPropertyChanged(nameof(ThermalLevel));
        OnPropertyChanged(nameof(DisplayNumber));
        OnPropertyChanged(nameof(DisplayUnit));
        OnPropertyChanged(nameof(DisplayLevel));
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        field = value;
        OnPropertyChanged(propertyName);
    }

    private void OnPropertyChanged(string? propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}