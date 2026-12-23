using System.IO;
using RigVitals.Models;
using RigVitals.Services;

namespace RigVitals.Tests;

/// <summary>
/// Covers the general-settings service: JSON persistence, clamping on load,
/// and corrupt-file fallback. Each test uses a throwaway general.json under the
/// temp directory. StartupTaskService (schtasks.exe) is intentionally out of scope —
/// tests never shell out.
/// </summary>
public sealed class GeneralSettingsTests : IDisposable
{
    private readonly string _settingsPath;
    private readonly GeneralSettingsService _service;

    public GeneralSettingsTests()
    {
        _settingsPath = Path.Combine(Path.GetTempPath(), $"rigvitals-general-{Guid.NewGuid():N}.json");
        _service = new GeneralSettingsService(_settingsPath);
    }

    public void Dispose()
    {
        if (File.Exists(_settingsPath))
            File.Delete(_settingsPath);
    }

    [Fact]
    public void Current_Defaults_AreSane()
    {
        Assert.Equal(1000, _service.Current.PollIntervalMs);
        Assert.Equal(1000, _service.Current.FpsPeriodMs);
        Assert.Equal(OverlayCorner.TopRight, _service.Current.OverlayCorner);
        Assert.True(_service.Current.AutoTrackForeground);
        Assert.False(_service.Current.StartMinimizedToTray);
    }

    [Fact]
    public void Edit_ThenLoad_RoundTripsThroughJson()
    {
        _service.Edit(s =>
        {
            s.PollIntervalMs = 2000;
            s.FpsPeriodMs = 500;
            s.OverlayCorner = OverlayCorner.BottomLeft;
            s.AutoTrackForeground = false;
            s.StartMinimizedToTray = true;
        });

        GeneralSettingsService reloaded = new GeneralSettingsService(_settingsPath);
        reloaded.Load();

        Assert.Equal(2000, reloaded.Current.PollIntervalMs);
        Assert.Equal(500, reloaded.Current.FpsPeriodMs);
        Assert.Equal(OverlayCorner.BottomLeft, reloaded.Current.OverlayCorner);
        Assert.False(reloaded.Current.AutoTrackForeground);
        Assert.True(reloaded.Current.StartMinimizedToTray);
        Assert.True(File.Exists(_settingsPath));
    }

    [Fact]
    public void Load_ClampsAboveRangeValues()
    {
        File.WriteAllText(_settingsPath, """
            { "PollIntervalMs": 999999, "FpsPeriodMs": 999999,
              "OverlayCorner": 1, "AutoTrackForeground": true, "StartMinimizedToTray": false }
            """);

        GeneralSettingsService reloaded = new GeneralSettingsService(_settingsPath);
        reloaded.Load();

        Assert.Equal(AppGeneralSettings.MaxPollIntervalMs, reloaded.Current.PollIntervalMs);
        Assert.Equal(AppGeneralSettings.MaxFpsPeriodMs, reloaded.Current.FpsPeriodMs);
    }

    [Fact]
    public void Load_ClampsBelowRangeValues()
    {
        File.WriteAllText(_settingsPath, """
            { "PollIntervalMs": 0, "FpsPeriodMs": -500,
              "OverlayCorner": 1, "AutoTrackForeground": true, "StartMinimizedToTray": false }
            """);

        GeneralSettingsService reloaded = new GeneralSettingsService(_settingsPath);
        reloaded.Load();

        Assert.Equal(AppGeneralSettings.MinPollIntervalMs, reloaded.Current.PollIntervalMs);
        Assert.Equal(AppGeneralSettings.MinFpsPeriodMs, reloaded.Current.FpsPeriodMs);
    }

    [Fact]
    public void Load_InvalidEnumValue_FallsBackToDefaults()
    {
        File.WriteAllText(_settingsPath, """{ "OverlayCorner": 99 }""");

        GeneralSettingsService reloaded = new GeneralSettingsService(_settingsPath);
        reloaded.Load(); // must not throw

        Assert.Equal(OverlayCorner.TopRight, reloaded.Current.OverlayCorner);
        Assert.Equal(1000, reloaded.Current.PollIntervalMs);
    }

    [Fact]
    public void Load_CorruptFile_FallsBackToDefaults()
    {
        File.WriteAllText(_settingsPath, "this is not json {{{");

        GeneralSettingsService reloaded = new GeneralSettingsService(_settingsPath);
        reloaded.Load(); // must not throw

        Assert.Equal(1000, reloaded.Current.PollIntervalMs);
        Assert.Equal(1000, reloaded.Current.FpsPeriodMs);
        Assert.Equal(OverlayCorner.TopRight, reloaded.Current.OverlayCorner);
        Assert.True(reloaded.Current.AutoTrackForeground);
        Assert.False(reloaded.Current.StartMinimizedToTray);
    }

    [Fact]
    public void Mutations_RaiseChangedEvent()
    {
        int changes = 0;
        _service.Changed += () => changes++;

        _service.Edit(s => s.PollIntervalMs = 500);
        _service.Edit(s => s.StartMinimizedToTray = true);

        Assert.Equal(2, changes);
    }
}