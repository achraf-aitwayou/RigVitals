using LibreHardwareMonitor.Hardware;
using RigVitals.Models;
using RigVitals.ViewModels;

namespace RigVitals.Tests;

/// <summary>
/// Verifies that each dashboard summary card picks the intended sensor:
/// CPU temperature, GPU core temperature, physical RAM usage, CPU fan RPM.
/// </summary>
public class SensorSelectionTests
{
    private static SensorStats MakeSensor(string name, HardwareType hardwareType, SensorType sensorType, double? value = null)
    {
        var stats = new SensorStats($"{hardwareType}|{name}", name, hardwareType.ToString(), hardwareType, sensorType);
        if (value.HasValue)
            stats.Update(value.Value);
        return stats;
    }

    // --- CPU card ---

    [Fact]
    public void PickCpuSensor_PrefersTctlTdieOverOtherTemperatures()
    {
        var candidates = new[]
        {
            MakeSensor("Core Max", HardwareType.Cpu, SensorType.Temperature, 55),
            MakeSensor("Tctl/Tdie", HardwareType.Cpu, SensorType.Temperature, 67),
            MakeSensor("System", HardwareType.SuperIO, SensorType.Temperature, 30),
            MakeSensor("CPU Total", HardwareType.Cpu, SensorType.Load, 12),
        };

        Assert.Equal("Tctl/Tdie", DashboardViewModel.PickCpuSensor(candidates)?.Name);
    }

    [Fact]
    public void PickCpuSensor_FallsBackToPackageThenLoadThenNull()
    {
        var packageOnly = new[] { MakeSensor("CPU Package", HardwareType.Cpu, SensorType.Temperature, 48) };
        Assert.Equal("CPU Package", DashboardViewModel.PickCpuSensor(packageOnly)?.Name);

        var loadOnly = new[] { MakeSensor("CPU Total", HardwareType.Cpu, SensorType.Load, 7) };
        Assert.Equal("CPU Total", DashboardViewModel.PickCpuSensor(loadOnly)?.Name);

        Assert.Null(DashboardViewModel.PickCpuSensor([]));
    }

    // --- GPU card ---

    [Fact]
    public void PickGpuSensor_PrefersCoreTemperature()
    {
        var candidates = new[]
        {
            MakeSensor("GPU Memory Junction", HardwareType.GpuNvidia, SensorType.Temperature, 78),
            MakeSensor("GPU Core", HardwareType.GpuNvidia, SensorType.Temperature, 64),
            MakeSensor("GPU Hot Spot", HardwareType.GpuNvidia, SensorType.Temperature, 71),
        };

        Assert.Equal("GPU Core", DashboardViewModel.PickGpuSensor(candidates)?.Name);
    }

    [Fact]
    public void PickGpuSensor_FallsBackToAnyTemperatureThenNull()
    {
        var hotspotOnly = new[] { MakeSensor("GPU Hot Spot", HardwareType.GpuAmd, SensorType.Temperature, 59) };
        Assert.Equal("GPU Hot Spot", DashboardViewModel.PickGpuSensor(hotspotOnly)?.Name);

        Assert.Null(DashboardViewModel.PickGpuSensor([]));
    }

    // --- Memory card ---

    [Fact]
    public void PickMemorySensor_IgnoresVirtualMemoryHardware()
    {
        var virtualUsed = new SensorStats("vm|used", "Memory Used", "Virtual Memory", HardwareType.Memory, SensorType.Data);
        virtualUsed.Update(99);

        var physicalUsed = new SensorStats("ram|used", "Memory Used", "Total Memory", HardwareType.Memory, SensorType.Data);
        physicalUsed.Update(12.5);
        var physicalAvailable = new SensorStats("ram|available", "Memory Available", "Total Memory", HardwareType.Memory, SensorType.Data);
        physicalAvailable.Update(3.5);

        var picked = DashboardViewModel.PickMemorySensor([virtualUsed, physicalUsed, physicalAvailable]);
        Assert.Equal("Total Memory", picked?.HardwareName);
        Assert.Equal("Memory Used", picked?.Name);
        Assert.Equal(12.5, picked?.Current);
    }

    [Fact]
    public void PickMemorySensor_FallsBackToLoadThenNull()
    {
        var loadOnly = new SensorStats("ram|load", "Memory", "Total Memory", HardwareType.Memory, SensorType.Load);
        loadOnly.Update(42);

        Assert.Equal("Memory", DashboardViewModel.PickMemorySensor([loadOnly])?.Name);
        Assert.Null(DashboardViewModel.PickMemorySensor([]));
    }

    // --- Cooling card ---

    [Fact]
    public void PickCoolingSensor_PrefersCpuFan()
    {
        var candidates = new[]
        {
            MakeSensor("System Fan", HardwareType.SuperIO, SensorType.Fan, 1200),
            MakeSensor("CPU Fan", HardwareType.SuperIO, SensorType.Fan, 800),
        };

        Assert.Equal("CPU Fan", DashboardViewModel.PickCoolingSensor(candidates)?.Name);
    }

    [Fact]
    public void PickCoolingSensor_FallsBackToHighestRpmThenNull()
    {
        var fans = new[]
        {
            MakeSensor("Chassis Fan", HardwareType.EmbeddedController, SensorType.Fan, 900),
            MakeSensor("System Fan", HardwareType.EmbeddedController, SensorType.Fan, 1500),
        };

        Assert.Equal("System Fan", DashboardViewModel.PickCoolingSensor(fans)?.Name);
        Assert.Null(DashboardViewModel.PickCoolingSensor([]));
    }
}