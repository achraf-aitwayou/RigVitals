using System.ComponentModel;
using RigVitals.Models;

namespace RigVitals.Tests;

public class SensorStatsTests
{
    private static SensorStats CreateSensor(int capacity = 300) =>
        new("test-id", "CPU Package", "Test CPU", LibreHardwareMonitor.Hardware.HardwareType.Cpu,
            LibreHardwareMonitor.Hardware.SensorType.Temperature, capacity);

    [Fact]
    public void Update_TracksCurrentMinMaxAvg()
    {
        var stats = CreateSensor();

        stats.Update(40);
        stats.Update(60);
        stats.Update(20);

        Assert.Equal(20, stats.Current);
        Assert.Equal(20, stats.Min);
        Assert.Equal(60, stats.Max);
        Assert.Equal(40, stats.Avg); // (40+60+20)/3
        Assert.Equal(3, stats.SampleCount);
        Assert.True(stats.HasValue);
    }

    [Fact]
    public void Update_IgnoresNaNAndNull_ForCurrentValue()
    {
        var stats = CreateSensor();

        stats.Update(50);
        stats.Update(double.NaN);

        Assert.Null(stats.Current);
        Assert.Equal(SensorDisplay.NotExposedText, stats.DisplayCurrent);
        // History is preserved even though the current value vanished.
        Assert.Equal(50, stats.Max);
        Assert.Equal(1, stats.SampleCount);
    }

    [Fact]
    public void Update_TreatsNullAsNotExposed()
    {
        var stats = CreateSensor();

        stats.Update(null);

        Assert.Null(stats.Current);
        Assert.Equal("Not exposed by driver", stats.DisplayCurrent);
        Assert.Equal(0, stats.SampleCount);
    }

    [Fact]
    public void Avg_UsesRollingWindowCapacity()
    {
        var stats = CreateSensor(capacity: 3);

        stats.Update(10);
        stats.Update(20);
        stats.Update(30);
        Assert.Equal(20, stats.Avg); // window = [10,20,30]

        stats.Update(40);
        Assert.Equal(30, stats.Avg); // window = [20,30,40], oldest evicted
        Assert.Equal(4, stats.SampleCount);
    }

    [Fact]
    public void Reset_ClearsAllStatistics()
    {
        var stats = CreateSensor();
        stats.Update(42);

        stats.Reset();

        Assert.Null(stats.Current);
        Assert.Null(stats.Min);
        Assert.Null(stats.Max);
        Assert.Null(stats.Avg);
        Assert.Equal(0, stats.SampleCount);
        Assert.Equal(SensorDisplay.NotExposedText, stats.DisplayCurrent);
    }

    [Fact]
    public void Update_RaisesPropertyChangedForDisplayProperties()
    {
        var stats = CreateSensor();
        var changed = new List<string?>();
        ((INotifyPropertyChanged)stats).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        stats.Update(55);

        Assert.Contains(nameof(SensorStats.DisplayCurrent), changed);
        Assert.Contains(nameof(SensorStats.DisplayMin), changed);
        Assert.Contains(nameof(SensorStats.DisplayMax), changed);
        Assert.Contains(nameof(SensorStats.DisplayAvg), changed);
        Assert.Contains(nameof(SensorStats.ThermalLevel), changed);
    }

    [Fact]
    public void Unit_IsDerivedFromSensorType()
    {
        Assert.Equal("°C", CreateSensor().Unit);

        var loadSensor = new SensorStats("id", "Load", "hw",
            LibreHardwareMonitor.Hardware.HardwareType.Cpu,
            LibreHardwareMonitor.Hardware.SensorType.Load);
        Assert.Equal("%", loadSensor.Unit);

        var dataSensor = new SensorStats("id", "Memory Used", "Total Memory",
            LibreHardwareMonitor.Hardware.HardwareType.Memory,
            LibreHardwareMonitor.Hardware.SensorType.Data);
        Assert.Equal("GB", dataSensor.Unit);
    }

    [Fact]
    public void RollingWindow_RejectsNonPositiveCapacity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RollingWindow(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RollingWindow(-5));
    }

    [Fact]
    public void RollingWindow_SnapshotReturnsInsertionOrder()
    {
        var window = new RollingWindow(3);
        window.Add(1);
        window.Add(2);
        window.Add(3);
        window.Add(4); // evicts 1

        Assert.Equal(new double[] { 2.0, 3.0, 4.0 }, window.Snapshot());
        Assert.Equal(3, window.Count);
        Assert.Equal(3.0, window.Average);
    }

    [Fact]
    public void RollingWindow_EmptyAverageIsNaN()
    {
        var window = new RollingWindow(4);
        Assert.True(double.IsNaN(window.Average));
        Assert.Equal(0, window.Count);
    }
}