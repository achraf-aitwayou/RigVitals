using System.Globalization;
using System.Threading;
using LibreHardwareMonitor.Hardware;
using RigVitals.Models;

namespace RigVitals.Tests;

public class SensorFallbackTests
{
    [Fact]
    public void Format_NullValue_ShowsNotExposedFallback()
    {
        Assert.Equal("Not exposed by driver", SensorDisplay.Format(null, "°C"));
    }

    [Fact]
    public void Format_NaNValue_ShowsNotExposedFallback()
    {
        Assert.Equal("Not exposed by driver", SensorDisplay.Format(double.NaN, "%"));
    }

    [Fact]
    public void Format_MissingHelper_MatchesFallbackConstant()
    {
        Assert.Equal(SensorDisplay.NotExposedText, SensorDisplay.FormatMissing("°C"));
        Assert.Equal("Not exposed by driver", SensorDisplay.FormatMissing("°C"));
    }

    [Fact]
    public void Format_Value_IsCultureInvariant()
    {
        CultureInfo original = Thread.CurrentThread.CurrentCulture;
        try
        {
            // A culture that uses ',' as the decimal separator must not change output.
            Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal("1234.5 °C", SensorDisplay.Format(1234.5, "°C"));
            Assert.Equal("0.0 %", SensorDisplay.Format(0.0, "%"));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = original;
        }
    }

    [Fact]
    public void Format_EmptyUnit_OmitsTrailingSpace()
    {
        Assert.Equal("42.0", SensorDisplay.Format(42.0, string.Empty));
    }

    [Theory]
    [InlineData(SensorType.Temperature, "°C")]
    [InlineData(SensorType.Load, "%")]
    [InlineData(SensorType.Clock, "MHz")]
    [InlineData(SensorType.Frequency, "MHz")]
    [InlineData(SensorType.Power, "W")]
    [InlineData(SensorType.Voltage, "V")]
    [InlineData(SensorType.Current, "A")]
    [InlineData(SensorType.Fan, "RPM")]
    [InlineData(SensorType.Throughput, "B/s")]
    [InlineData(SensorType.Data, "GB")]
    [InlineData(SensorType.SmallData, "MB")]
    [InlineData(SensorType.Control, "")]
    public void UnitFor_MapsKnownSensorTypes(SensorType sensorType, string expectedUnit)
    {
        Assert.Equal(expectedUnit, SensorDisplay.UnitFor(sensorType));
    }
}