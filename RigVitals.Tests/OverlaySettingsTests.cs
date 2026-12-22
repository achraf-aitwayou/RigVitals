using System.IO;
using RigVitals.Models;
using RigVitals.Services;

namespace RigVitals.Tests;

/// <summary>
/// Covers the overlay-HUD styling service: JSON persistence, clamping on load,
/// the Ctrl+Shift+B stealth toggle, preset cycling, and preset lookup.
/// Each test uses a throwaway overlay.json under the temp directory.
/// </summary>
public sealed class OverlaySettingsTests : IDisposable
{
    private readonly string _settingsPath;
    private readonly ThemeService _theme;
    private readonly OverlaySettingsService _service;

    public OverlaySettingsTests()
    {
        _settingsPath = Path.Combine(Path.GetTempPath(), $"rigvitals-overlay-{Guid.NewGuid():N}.json");
        _theme = new ThemeService();
        _service = new OverlaySettingsService(_theme, _settingsPath);
    }

    public void Dispose()
    {
        if (File.Exists(_settingsPath))
            File.Delete(_settingsPath);
    }

    [Fact]
    public void Edit_ThenLoad_RoundTripsThroughJson()
    {
        _service.Edit(s =>
        {
            s.BackgroundOpacity = 42;
            s.TextScale = 20;
            s.TextShadow = false;
            s.ShowFooterHint = true;
            s.ValueColor = "#123456";
        });

        OverlaySettingsService reloaded = new OverlaySettingsService(_theme, _settingsPath);
        reloaded.Load();

        Assert.Equal(42, reloaded.Current.BackgroundOpacity);
        Assert.Equal(20, reloaded.Current.TextScale);
        Assert.False(reloaded.Current.TextShadow);
        Assert.True(reloaded.Current.ShowFooterHint);
        Assert.Equal("#123456", reloaded.Current.ValueColor);
        Assert.True(File.Exists(_settingsPath));
    }

    [Fact]
    public void Load_ClampsOutOfRangeValues()
    {
        File.WriteAllText(_settingsPath, """
            { "Name": "Custom", "BackgroundOpacity": 500, "TextScale": 99,
              "TextShadow": true, "ShowFooterHint": false,
              "LabelColor": "#9A9AA6", "ValueColor": "#4ADE80", "FpsColor": "#4ADE80",
              "HotColor": "#F97316", "CardTint": "#141418" }
            """);

        OverlaySettingsService reloaded = new OverlaySettingsService(_theme, _settingsPath);
        reloaded.Load();

        Assert.Equal(95, reloaded.Current.BackgroundOpacity);   // clamped to the 0–95 range
        Assert.Equal(14, reloaded.Current.TextScale);            // out-of-range scale falls back to default
        Assert.Equal("Custom", reloaded.CurrentPresetName);
    }

    [Fact]
    public void Load_CorruptFile_FallsBackToDefaults()
    {
        File.WriteAllText(_settingsPath, "this is not json {{{");

        OverlaySettingsService reloaded = new OverlaySettingsService(_theme, _settingsPath);
        reloaded.Load(); // must not throw

        Assert.Equal(OverlaySettings.BuiltInPresets[0].Name, reloaded.Current.Name);
        Assert.Equal(OverlaySettings.BuiltInPresets[0].BackgroundOpacity, reloaded.Current.BackgroundOpacity);
    }

    [Fact]
    public void ToggleStealth_SwapsBetweenZeroAndLastNonZeroOpacity()
    {
        // The default preset ships at 0% (floating text); the service remembers 65% as the last non-zero.
        Assert.Equal(0, _service.Current.BackgroundOpacity);

        _service.ToggleStealth();
        Assert.Equal(65, _service.Current.BackgroundOpacity);

        _service.ToggleStealth();
        Assert.Equal(0, _service.Current.BackgroundOpacity);

        _service.Edit(s => s.BackgroundOpacity = 30);
        _service.ToggleStealth();
        Assert.Equal(0, _service.Current.BackgroundOpacity);

        _service.ToggleStealth();
        Assert.Equal(30, _service.Current.BackgroundOpacity);
    }

    [Fact]
    public void CyclePreset_AdvancesInOrderAndWrapsAround()
    {
        IReadOnlyList<string> names = _service.PresetNames;
        Assert.Equal("RigVitals Cyan", _service.CurrentPresetName);

        for (int i = 1; i <= names.Count; i++)
        {
            _service.CyclePreset();
            Assert.Equal(names[i % names.Count], _service.CurrentPresetName);
        }

        // Full cycle returns to the first preset.
        Assert.Equal(names[0], _service.CurrentPresetName);
    }

    [Fact]
    public void ApplyPreset_IsCaseInsensitive_AndUnknownNameIsNoOp()
    {
        _service.ApplyPreset("afterburner red");
        Assert.Equal("Afterburner Red", _service.CurrentPresetName);
        Assert.Equal(OverlaySettings.BuiltInPresets[2].ValueColor, _service.Current.ValueColor);

        _service.ApplyPreset("no such preset");
        Assert.Equal("Afterburner Red", _service.CurrentPresetName); // unchanged
    }

    [Fact]
    public void ApplyPreset_MatchAppSkin_DerivesColorsFromLiveTheme()
    {
        _service.ApplyPreset(OverlaySettings.MatchSkinPresetName);

        Assert.Equal(_theme.Current.SubtleText, _service.Current.LabelColor);
        Assert.Equal(_theme.Current.Normal, _service.Current.ValueColor);
        Assert.Equal(_theme.Current.Hot, _service.Current.HotColor);
        Assert.Equal(_theme.Current.CardBackground, _service.Current.CardTint);
    }

    [Fact]
    public void Mutations_RaiseChangedEvent()
    {
        int changes = 0;
        _service.Changed += () => changes++;

        _service.Edit(s => s.TextScale = 16);
        _service.ToggleStealth();
        _service.CyclePreset();
        _service.ApplyPreset("FPS Green");

        Assert.Equal(4, changes);
    }
}