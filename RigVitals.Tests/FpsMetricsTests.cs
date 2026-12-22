using System.ComponentModel;
using RigVitals.Models;

namespace RigVitals.Tests;

public class FpsMetricsTests
{
    [Fact]
    public void Update_AcceptsValidSample()
    {
        var fps = new FpsMetrics();

        fps.Update(60);

        Assert.Equal(60, fps.CurrentFps);
        Assert.True(fps.HasValue);
        Assert.Equal(1, fps.SampleCount);
        Assert.Equal(1000.0 / 60.0, fps.AvgFrameMs!.Value, 6); // mean frametime in ms
        Assert.Equal("60.0", fps.DisplayFps);
        Assert.Equal("--", fps.DisplayLow1); // not enough samples yet
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Update_RejectsInvalidSamples(double bad)
    {
        var fps = new FpsMetrics();
        fps.Update(120); // establish history

        fps.Update(bad);

        Assert.Null(fps.CurrentFps);
        Assert.False(fps.HasValue);
        // History is preserved: the valid sample still counts.
        Assert.Equal(1, fps.SampleCount);
        Assert.Equal(1000.0 / 120.0, fps.AvgFrameMs!.Value, 6);
        Assert.Equal("--", fps.DisplayFps);
    }

    [Fact]
    public void Update_RejectsNull()
    {
        var fps = new FpsMetrics();
        fps.Update(60);

        fps.Update(null);

        Assert.Null(fps.CurrentFps);
        Assert.Equal(1, fps.SampleCount);
        // History is preserved, so the frametime display keeps the last mean.
        Assert.Equal("16.67 ms", fps.DisplayFrameMs);
    }

    [Fact]
    public void Low1PercentFps_IsNullUntilMinSamples()
    {
        var fps = new FpsMetrics();

        for (int i = 0; i < FpsMetrics.MinSamplesForLow1 - 1; i++)
            fps.Update(60);

        Assert.Null(fps.Low1PercentFps);
        Assert.Equal("--", fps.DisplayLow1);

        fps.Update(60); // the 100th sample unlocks the 1%-low

        Assert.NotNull(fps.Low1PercentFps);
        Assert.Equal(FpsMetrics.MinSamplesForLow1, fps.SampleCount);
    }

    [Fact]
    public void Low1PercentFps_UsesWorstOnePercentFrametimes()
    {
        var fps = new FpsMetrics();

        // 99 samples at 100 fps (10 ms) + 1 sample at 1000 fps (1 ms).
        // Worst 1% of 100 samples = the single worst frametime (10 ms) -> 100 fps.
        for (int i = 0; i < 99; i++)
            fps.Update(100);
        fps.Update(1000);

        Assert.NotNull(fps.Low1PercentFps);
        Assert.Equal(100, fps.Low1PercentFps!.Value, 3);
    }

    [Fact]
    public void AvgFrameMs_TracksRollingWindow()
    {
        var fps = new FpsMetrics(historyCapacity: 3);

        fps.Update(100); // 10 ms
        fps.Update(50);  // 20 ms
        fps.Update(25);  // 40 ms

        // Window holds the last 3 frametimes: (10+20+40)/3 = 23.33 ms
        Assert.Equal(23.333, fps.AvgFrameMs!.Value, 2);
        Assert.Equal(3, fps.SampleCount);
    }

    [Fact]
    public void DisplayProperties_ShowDashWhenEmpty()
    {
        var fps = new FpsMetrics();

        Assert.Equal("--", fps.DisplayFps);
        Assert.Equal("--", fps.DisplayLow1);
        Assert.Equal("--", fps.DisplayFrameMs);
    }

    [Fact]
    public void DisplayProperties_FormatWhenPopulated()
    {
        var fps = new FpsMetrics();
        fps.Update(59.94);

        Assert.Equal("59.9", fps.DisplayFps);
        Assert.EndsWith(" ms", fps.DisplayFrameMs);
    }

    [Fact]
    public void Reset_ClearsEverything()
    {
        var fps = new FpsMetrics();
        fps.Update(60);
        fps.Update(60);

        fps.Reset();

        Assert.Null(fps.CurrentFps);
        Assert.Null(fps.AvgFrameMs);
        Assert.Null(fps.Low1PercentFps);
        Assert.Equal(0, fps.SampleCount);
        Assert.False(fps.HasValue);
        Assert.Equal("--", fps.DisplayFps);
    }

    [Fact]
    public void Update_RaisesPropertyChangedForDisplayProperties()
    {
        var fps = new FpsMetrics();
        var raised = new List<string?>();
        ((INotifyPropertyChanged)fps).PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        fps.Update(60);

        Assert.Contains(nameof(FpsMetrics.DisplayFps), raised);
        Assert.Contains(nameof(FpsMetrics.DisplayLow1), raised);
        Assert.Contains(nameof(FpsMetrics.DisplayFrameMs), raised);
        Assert.Contains(nameof(FpsMetrics.HasValue), raised);
    }
}