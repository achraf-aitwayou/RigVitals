using LibreHardwareMonitor.Hardware;
using RigVitals.Models;

namespace RigVitals.Tests;

public class ThermalStatusTests
{
    [Theory]
    [InlineData(0.0, ThermalLevel.Normal)]
    [InlineData(69.9, ThermalLevel.Normal)]
    [InlineData(70.0, ThermalLevel.Warm)]
    [InlineData(84.9, ThermalLevel.Warm)]
    [InlineData(85.0, ThermalLevel.Hot)]
    [InlineData(94.9, ThermalLevel.Hot)]
    [InlineData(95.0, ThermalLevel.Critical)]
    [InlineData(105.0, ThermalLevel.Critical)]
    public void ClassifyTemperature_UsesDocumentedThresholds(double value, ThermalLevel expected)
    {
        Assert.Equal(expected, ThermalStatus.ClassifyTemperature(value));
    }

    [Fact]
    public void ClassifyTemperature_NullAndNaN_AreUnknown()
    {
        Assert.Equal(ThermalLevel.Unknown, ThermalStatus.ClassifyTemperature(null));
        Assert.Equal(ThermalLevel.Unknown, ThermalStatus.ClassifyTemperature(double.NaN));
    }

    [Theory]
    [InlineData(0.0, ThermalLevel.Normal)]
    [InlineData(59.9, ThermalLevel.Normal)]
    [InlineData(60.0, ThermalLevel.Warm)]
    [InlineData(84.9, ThermalLevel.Warm)]
    [InlineData(85.0, ThermalLevel.Hot)]
    [InlineData(94.9, ThermalLevel.Hot)]
    [InlineData(95.0, ThermalLevel.Critical)]
    public void ClassifyLoad_UsesDocumentedThresholds(double value, ThermalLevel expected)
    {
        Assert.Equal(expected, ThermalStatus.ClassifyLoad(value));
    }

    [Fact]
    public void Classify_LoadDispatchesBySensorType()
    {
        Assert.Equal(ThermalLevel.Warm, ThermalStatus.Classify(SensorType.Load, 75));
        Assert.Equal(ThermalLevel.Warm, ThermalStatus.Classify(SensorType.Temperature, 75));
    }

    [Fact]
    public void Classify_NonThermalSensorTypes_AreUnknown()
    {
        Assert.Equal(ThermalLevel.Unknown, ThermalStatus.Classify(SensorType.Voltage, 12.0));
        Assert.Equal(ThermalLevel.Unknown, ThermalStatus.Classify(SensorType.Clock, 4500.0));
        Assert.Equal(ThermalLevel.Unknown, ThermalStatus.Classify(SensorType.Fan, 1200.0));
    }
}