using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using RigVitals.Models;
using RigVitals.Services;

namespace RigVitals.ViewModels;

/// <summary>
/// Live strip-chart series backed by ScottPlot's DataLogger + Slide axis manager.
/// Kept in the ViewModel layer so the views stay dumb and the logic is testable.
/// </summary>
public sealed partial class GraphsViewModel : ObservableObject
{
    public LiveSeries CpuTemperature { get; } = new("CPU temperature", "°C", new ScottPlot.Color(239, 68, 68));

    public LiveSeries GpuTemperature { get; } = new("GPU temperature", "°C", new ScottPlot.Color(249, 115, 22));

    public LiveSeries CpuLoad { get; } = new("CPU load", "%", new ScottPlot.Color(59, 130, 246));

    public LiveSeries NetworkThroughput { get; } = new("Network throughput", "B/s", new ScottPlot.Color(34, 197, 94));

    public ObservableCollection<LiveSeries> Series { get; } = [];

    public GraphsViewModel()
    {
        Series.Add(CpuTemperature);
        Series.Add(GpuTemperature);
        Series.Add(CpuLoad);
        Series.Add(NetworkThroughput);
    }

    /// <summary>
    /// Recolors all four strip charts from a theme: series line colors, figure/data
    /// backgrounds, and axis + title text. Invalid hex slots fall back to the shipped defaults.
    /// </summary>
    public void ApplyTheme(AppThemeSettings theme)
    {
        ScottPlot.Color figure = ToPlotColor(theme.WindowBackground, new ScottPlot.Color(22, 22, 26));
        ScottPlot.Color data = ToPlotColor(theme.PanelBackground, new ScottPlot.Color(30, 30, 36));
        ScottPlot.Color text = ToPlotColor(theme.Text, new ScottPlot.Color(243, 244, 246));

        CpuTemperature.Recolor(ToPlotColor(theme.Series1, new ScottPlot.Color(239, 68, 68)), figure, data, text);
        GpuTemperature.Recolor(ToPlotColor(theme.Series2, new ScottPlot.Color(249, 115, 22)), figure, data, text);
        CpuLoad.Recolor(ToPlotColor(theme.Series3, new ScottPlot.Color(59, 130, 246)), figure, data, text);
        NetworkThroughput.Recolor(ToPlotColor(theme.Series4, new ScottPlot.Color(34, 197, 94)), figure, data, text);
    }

    /// <summary>
    /// Parses a theme color slot into a ScottPlot color. ScottPlot's own FromHex never throws
    /// (invalid input yields garbage channels), so values are validated through the WPF
    /// ColorConverter first and invalid slots fall back to the shipped default.
    /// </summary>
    private static ScottPlot.Color ToPlotColor(string? hex, ScottPlot.Color fallback) =>
        ThemeService.TryParseColor(hex, out System.Windows.Media.Color wpf)
            ? new ScottPlot.Color(wpf.R, wpf.G, wpf.B, wpf.A)
            : fallback;

    public void Apply(MonitorSnapshot snapshot)
    {
        double? cpuTemp = MaxOf(snapshot, s => s.HardwareType == LibreHardwareMonitor.Hardware.HardwareType.Cpu
            && s.SensorType == LibreHardwareMonitor.Hardware.SensorType.Temperature);
        if (cpuTemp.HasValue)
            CpuTemperature.Add(cpuTemp.Value);

        double? gpuTemp = MaxOf(snapshot, s => (s.HardwareType is LibreHardwareMonitor.Hardware.HardwareType.GpuNvidia
                or LibreHardwareMonitor.Hardware.HardwareType.GpuAmd
                or LibreHardwareMonitor.Hardware.HardwareType.GpuIntel)
            && s.SensorType == LibreHardwareMonitor.Hardware.SensorType.Temperature);
        if (gpuTemp.HasValue)
            GpuTemperature.Add(gpuTemp.Value);

        double? cpuLoad = MaxOf(snapshot, s => s.HardwareType == LibreHardwareMonitor.Hardware.HardwareType.Cpu
            && s.SensorType == LibreHardwareMonitor.Hardware.SensorType.Load);
        if (cpuLoad.HasValue)
            CpuLoad.Add(cpuLoad.Value);

        double? network = SumOf(snapshot, s => s.HardwareType == LibreHardwareMonitor.Hardware.HardwareType.Network
            && (s.SensorType == LibreHardwareMonitor.Hardware.SensorType.Throughput
                || s.SensorType == LibreHardwareMonitor.Hardware.SensorType.Load));
        if (network.HasValue)
            NetworkThroughput.Add(network.Value);
    }

    private static double? MaxOf(MonitorSnapshot snapshot, Func<SensorStats, bool> filter)
    {
        double? max = null;
        foreach (SensorStats sensor in snapshot.Sensors)
        {
            if (filter(sensor) && sensor.Current.HasValue && (!max.HasValue || sensor.Current.Value > max.Value))
                max = sensor.Current;
        }
        return max;
    }

    private static double? SumOf(MonitorSnapshot snapshot, Func<SensorStats, bool> filter)
    {
        double sum = 0;
        bool any = false;
        foreach (SensorStats sensor in snapshot.Sensors)
        {
            if (filter(sensor) && sensor.Current.HasValue)
            {
                sum += sensor.Current.Value;
                any = true;
            }
        }
        return any ? sum : null;
    }
}