using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibreHardwareMonitor.Hardware;
using RigVitals.Models;

namespace RigVitals.ViewModels;

/// <summary>
/// Groups sensors by hardware type for the dashboard. Sensor rows are stable
/// <see cref="SensorStats"/> instances that update in place via INPC.
/// </summary>
public sealed partial class DashboardViewModel : ObservableObject
{
    public ObservableCollection<SensorGroupViewModel> Groups { get; } = [];

    private readonly Dictionary<HardwareType, SensorGroupViewModel> _groups = [];

    // Summary cards for the top row. Each card is filled by a type/name-aware
    // picker (see the Pick*Sensor methods below) so the intended sensor wins
    // over unrelated ones; bindings refresh via INPC.
    public SummaryCardViewModel CpuCard { get; } = new("CPU");
    public SummaryCardViewModel GpuCard { get; } = new("GPU");
    public SummaryCardViewModel MemoryCard { get; } = new("Memory");
    public SummaryCardViewModel CoolingCard { get; } = new("Cooling");

    /// <summary>PresentMon-derived FPS statistics (updated via <see cref="ApplyFps"/>).</summary>
    public FpsMetrics Fps { get; } = new();

    /// <summary>Called on the UI thread for every FPS sample.</summary>
    public void ApplyFps(double? fps) => Fps.Update(fps);

    /// <summary>Clears all FPS statistics (called when the tracked process changes).</summary>
    public void ResetFps() => Fps.Reset();

    /// <summary>
    /// Collects candidate sensors for <paramref name="types"/> and lets
    /// <paramref name="picker"/> choose which one the card displays.
    /// </summary>
    private void SetSummarySensor(SummaryCardViewModel card, Func<IEnumerable<SensorStats>, SensorStats?> picker, params HardwareType[] types)
    {
        List<SensorStats> candidates = [];
        foreach (HardwareType type in types)
        {
            if (_groups.TryGetValue(type, out SensorGroupViewModel? group))
                candidates.AddRange(group.Sensors);
        }

        SensorStats? found = picker(candidates);
        if (!ReferenceEquals(card.Sensor, found))
            card.Sensor = found;
    }

    private void UpdateSummarySensors()
    {
        SetSummarySensor(CpuCard, PickCpuSensor, HardwareType.Cpu, HardwareType.SuperIO, HardwareType.Motherboard, HardwareType.EmbeddedController);
        SetSummarySensor(GpuCard, PickGpuSensor, HardwareType.GpuNvidia, HardwareType.GpuAmd, HardwareType.GpuIntel);
        SetSummarySensor(MemoryCard, PickMemorySensor, HardwareType.Memory);
        SetSummarySensor(CoolingCard, PickCoolingSensor, HardwareType.Cooler, HardwareType.Motherboard, HardwareType.SuperIO, HardwareType.EmbeddedController, HardwareType.GpuNvidia, HardwareType.GpuAmd, HardwareType.GpuIntel);
    }

    // --- Summary-card sensor pickers (public static so they can be unit tested) ---

    /// <summary>
    /// CPU card: prefers AMD Tctl/Tdie, then Intel "Package", then any CPU
    /// temperature; finally falls back to the "CPU Total" load sensor.
    /// </summary>
    public static SensorStats? PickCpuSensor(IEnumerable<SensorStats> candidates)
    {
        List<SensorStats> temps = candidates.Where(s => s.SensorType == SensorType.Temperature && s.HasValue).ToList();
        return temps.FirstOrDefault(s => s.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase)
                                      || s.Name.Contains("Tdie", StringComparison.OrdinalIgnoreCase))
            ?? temps.FirstOrDefault(s => s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase))
            ?? temps.FirstOrDefault(s => s.HardwareType == HardwareType.Cpu)
            ?? temps.FirstOrDefault(s => s.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase))
            ?? temps.FirstOrDefault()
            ?? candidates.FirstOrDefault(s => s.SensorType == SensorType.Load && s.Name.Contains("Total", StringComparison.OrdinalIgnoreCase) && s.HasValue)
            ?? candidates.FirstOrDefault(s => s.SensorType == SensorType.Load && s.HasValue);
    }

    /// <summary>
    /// GPU card: prefers the core temperature ("GPU Core" on NVIDIA/AMD/Intel),
    /// then any GPU temperature, then a load sensor.
    /// </summary>
    public static SensorStats? PickGpuSensor(IEnumerable<SensorStats> candidates)
    {
        List<SensorStats> temps = candidates.Where(s => s.SensorType == SensorType.Temperature && s.HasValue).ToList();
        return temps.FirstOrDefault(s => s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase))
            ?? temps.FirstOrDefault()
            ?? candidates.FirstOrDefault(s => s.SensorType == SensorType.Load && s.HasValue);
    }

    /// <summary>
    /// Memory card: physical RAM only. LHM also exposes a "Virtual Memory"
    /// hardware (page file) whose sensors share the same names, so candidates
    /// are filtered by <see cref="SensorStats.HardwareName"/> before selection.
    /// </summary>
    public static SensorStats? PickMemorySensor(IEnumerable<SensorStats> candidates)
    {
        List<SensorStats> physical = candidates
            .Where(s => s.HardwareName.Equals("Total Memory", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (physical.Count == 0)
            physical = candidates.ToList(); // unknown layout: degrade gracefully

        return physical.FirstOrDefault(s => s.SensorType == SensorType.Data && s.Name.Contains("Used", StringComparison.OrdinalIgnoreCase) && s.HasValue)
            ?? physical.FirstOrDefault(s => s.SensorType == SensorType.Data && s.HasValue)
            ?? physical.FirstOrDefault(s => s.SensorType == SensorType.Load && s.HasValue)
            ?? physical.FirstOrDefault(s => s.HasValue);
    }

    /// <summary>
    /// Cooling card: prefers the "CPU Fan" tachometer, then any CPU-named fan,
    /// then a pump, then the highest-RPM fan available.
    /// </summary>
    public static SensorStats? PickCoolingSensor(IEnumerable<SensorStats> candidates)
    {
        List<SensorStats> fans = candidates.Where(s => s.SensorType == SensorType.Fan && s.HasValue).ToList();
        return fans.FirstOrDefault(s => s.Name.Equals("CPU Fan", StringComparison.OrdinalIgnoreCase))
            ?? fans.FirstOrDefault(s => s.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase))
            ?? fans.FirstOrDefault(s => s.Name.Contains("Pump", StringComparison.OrdinalIgnoreCase))
            ?? fans.OrderByDescending(s => s.Current ?? 0).FirstOrDefault();
    }

    public void Apply(MonitorSnapshot snapshot)
    {
        foreach (SensorStats sensor in snapshot.Sensors)
        {
            if (!_groups.TryGetValue(sensor.HardwareType, out SensorGroupViewModel? group))
            {
                group = new SensorGroupViewModel(TitleFor(sensor.HardwareType));
                _groups[sensor.HardwareType] = group;
                Groups.Add(group);
            }
            group.AddSensor(sensor);
        }
        UpdateSummarySensors();
    }

    public static string TitleFor(HardwareType hardwareType) => hardwareType switch
    {
        HardwareType.Cpu => "CPU",
        HardwareType.GpuNvidia => "GPU (NVIDIA)",
        HardwareType.GpuAmd => "GPU (AMD)",
        HardwareType.GpuIntel => "GPU (Intel)",
        HardwareType.Motherboard => "Motherboard",
        HardwareType.SuperIO => "Super I/O",
        HardwareType.Storage => "Storage",
        HardwareType.Network => "Network",
        HardwareType.Memory => "Memory",
        HardwareType.Cooler => "Cooler",
        HardwareType.EmbeddedController => "Embedded Controller",
        HardwareType.Psu => "PSU",
        HardwareType.Battery => "Battery",
        HardwareType.PowerMonitor => "Power Monitor",
        _ => hardwareType.ToString(),
    };
}

/// <summary>One dashboard card: a hardware type and its sensors.</summary>
public sealed partial class SensorGroupViewModel : ObservableObject
{
    private readonly HashSet<string> _sensorIds = [];

    [ObservableProperty]
    private string _title;

    public ObservableCollection<SensorStats> Sensors { get; } = [];

    public SensorGroupViewModel(string title)
    {
        _title = title;
    }

    public void AddSensor(SensorStats sensor)
    {
        if (_sensorIds.Add(sensor.Id))
            Sensors.Add(sensor);
    }
}

/// <summary>A summary card: a fixed title plus the sensor to display.</summary>
public sealed partial class SummaryCardViewModel : ObservableObject
{
    [ObservableProperty]
    private SensorStats? _sensor;

    public string Title { get; }

    public SummaryCardViewModel(string title)
    {
        Title = title;
    }
}
