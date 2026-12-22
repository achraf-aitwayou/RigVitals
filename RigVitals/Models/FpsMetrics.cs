using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace RigVitals.Models;

/// <summary>
/// Rolling FPS statistics derived from PresentMon-ETW present events.
/// Pure logic — unit-testable without WPF or PresentMon dependencies.
/// Mirrors the shape of <see cref="SensorStats"/> (nullable backing fields,
/// INotifyPropertyChanged, bounded rolling window).
/// </summary>
public sealed class FpsMetrics : INotifyPropertyChanged
{
    /// <summary>Minimum number of samples before the 1%-low value is computed.</summary>
    public const int MinSamplesForLow1 = 100;

    private readonly RollingWindow _frametimes;

    private double? _currentFps;
    private double? _avgFrameMs;
    private double? _low1Fps;
    private int _sampleCount;

    /// <param name="historyCapacity">
    /// Size of the rolling frametime window. 600 samples ≈ 10 minutes at 1 Hz.
    /// </param>
    public FpsMetrics(int historyCapacity = 600)
    {
        _frametimes = new RollingWindow(historyCapacity);
    }

    /// <summary>Most recent FPS sample, or null when no valid sample has arrived.</summary>
    public double? CurrentFps
    {
        get => _currentFps;
        private set => SetField(ref _currentFps, value);
    }

    /// <summary>Mean frametime (ms) over the rolling window, or null when empty.</summary>
    public double? AvgFrameMs
    {
        get => _avgFrameMs;
        private set => SetField(ref _avgFrameMs, value);
    }

    /// <summary>
    /// 1%-low FPS: 1000 / (mean of the worst 1% frametimes in the window).
    /// Null until at least <see cref="MinSamplesForLow1"/> valid samples have arrived.
    /// </summary>
    public double? Low1PercentFps
    {
        get => _low1Fps;
        private set => SetField(ref _low1Fps, value);
    }

    /// <summary>Total number of valid samples accepted since construction/reset.</summary>
    public int SampleCount
    {
        get => _sampleCount;
        private set => SetField(ref _sampleCount, value);
    }

    public bool HasValue => _currentFps.HasValue;

    /// <summary>Current FPS formatted for display ("F1"), or "--" when no data.</summary>
    public string DisplayFps => FormatOrDash(_currentFps, "F1");

    /// <summary>1%-low FPS formatted for display ("F1"), or "--" until enough samples.</summary>
    public string DisplayLow1 => FormatOrDash(_low1Fps, "F1");

    /// <summary>Mean frametime formatted for display ("F2 ms"), or "--" when empty.</summary>
    public string DisplayFrameMs => _avgFrameMs.HasValue
        ? FormatOrDash(_avgFrameMs, "F2") + " ms"
        : "--";

    /// <summary>
    /// Records a new FPS sample. Values that are null, NaN, infinite or &lt;= 0 are
    /// treated as "no data" and clear <see cref="CurrentFps"/> (history is preserved).
    /// </summary>
    public void Update(double? fps)
    {
        if (fps.HasValue && !double.IsNaN(fps.Value) && !double.IsInfinity(fps.Value) && fps.Value > 0)
        {
            CurrentFps = fps.Value;
            _frametimes.Add(1000.0 / fps.Value);
            AvgFrameMs = _frametimes.Average;
            Low1PercentFps = ComputeLow1PercentFps();
            SampleCount = _sampleCount + 1;
            RaiseDisplayProperties();
        }
        else
        {
            CurrentFps = null;
            RaiseDisplayProperties();
        }
    }

    /// <summary>Clears all statistics (used when the target process changes or monitoring restarts).</summary>
    public void Reset()
    {
        _frametimes.Clear();
        CurrentFps = null;
        AvgFrameMs = null;
        Low1PercentFps = null;
        SampleCount = 0;
        RaiseDisplayProperties();
    }

    private double? ComputeLow1PercentFps()
    {
        int count = _frametimes.Count;
        if (count < MinSamplesForLow1)
            return null;

        // Worst 1% of frametimes (at least one sample). Sorting a bounded buffer of
        // <= historyCapacity doubles per update is cheap at ~1 sample/second.
        int worst = Math.Max(1, count / 100);
        double[] sorted = _frametimes.Snapshot().ToArray();
        Array.Sort(sorted);

        double sum = 0;
        for (int i = sorted.Length - worst; i < sorted.Length; i++)
            sum += sorted[i];

        double avgWorstMs = sum / worst;
        return avgWorstMs > 0 ? 1000.0 / avgWorstMs : null;
    }

    private static string FormatOrDash(double? value, string format)
    {
        return value.HasValue
            ? value.Value.ToString(format, CultureInfo.InvariantCulture)
            : "--";
    }

    private void RaiseDisplayProperties()
    {
        OnPropertyChanged(nameof(DisplayFps));
        OnPropertyChanged(nameof(DisplayLow1));
        OnPropertyChanged(nameof(DisplayFrameMs));
        OnPropertyChanged(nameof(HasValue));
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        field = value;
        OnPropertyChanged(propertyName);
    }

    private void OnPropertyChanged(string? propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public event PropertyChangedEventHandler? PropertyChanged;
}