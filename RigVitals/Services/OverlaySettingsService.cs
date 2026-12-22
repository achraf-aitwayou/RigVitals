using System.IO;
using System.Text.Json;
using RigVitals.Models;

namespace RigVitals.Services;

/// <summary>
/// Owns the active <see cref="OverlaySettings"/>, persists it to
/// %LocalAppData%\RigVitals\overlay.json, and raises <see cref="Changed"/>
/// on every mutation so the overlay VM and settings UI stay in sync.
/// </summary>
public sealed class OverlaySettingsService
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RigVitals");
    private static readonly string SettingsFilePath = Path.Combine(SettingsDirectory, "overlay.json");

    private readonly ThemeService _theme;
    private readonly string _settingsFilePath;
    private int _lastNonZeroOpacity = 65;

    /// <summary>Raised after the active overlay settings change (any mutation path).</summary>
    public event Action? Changed;

    public OverlaySettings Current { get; private set; } = OverlaySettings.BuiltInPresets[0].Clone();

    /// <summary>Name of the preset that produced <see cref="Current"/> (may be stale after manual edits).</summary>
    public string? CurrentPresetName { get; private set; } = OverlaySettings.BuiltInPresets[0].Name;

    /// <summary>Preset names in cycle order — the picker source.</summary>
    public IReadOnlyList<string> PresetNames { get; } =
        OverlaySettings.BuiltInPresets.Select(p => p.Name).ToList();

    public OverlaySettingsService(ThemeService theme, string? settingsFilePath = null)
    {
        _theme = theme;
        _settingsFilePath = settingsFilePath ?? SettingsFilePath;
    }

    /// <summary>Loads the persisted overlay file, if any. Corrupt files fall back to the default.</summary>
    public void Load()
    {
        try
        {
            if (!File.Exists(_settingsFilePath))
                return;

            OverlaySettings? state = JsonSerializer.Deserialize<OverlaySettings>(File.ReadAllText(_settingsFilePath));
            if (state == null)
                return;

            state.Name = string.IsNullOrWhiteSpace(state.Name) ? Current.Name : state.Name;
            state.BackgroundOpacity = Math.Clamp(state.BackgroundOpacity, 0, 95);
            state.TextScale = state.TextScale is >= 8 and <= 32 ? state.TextScale : 14;
            Current = state;
            CurrentPresetName = state.Name;
        }
        catch (Exception)
        {
            // Unreadable or corrupt file — keep the built-in default.
        }
    }

    /// <summary>Persists the active overlay settings.</summary>
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsFilePath)!);
            File.WriteAllText(_settingsFilePath,
                JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception)
        {
            // Persistence is best-effort; the running session keeps the new styling regardless.
        }
    }

    /// <summary>Mutates the live settings, persists, and notifies.</summary>
    public void Edit(Action<OverlaySettings> mutate)
    {
        mutate(Current);
        Save();
        Changed?.Invoke();
    }

    /// <summary>Applies the named preset (case-insensitive) and persists the choice.</summary>
    public void ApplyPreset(string name)
    {
        int index = IndexOfPreset(name);
        if (index < 0)
            return;

        ApplyPresetAt(index);
    }

    /// <summary>Advances to the next preset in <see cref="PresetNames"/> (wraps around).</summary>
    public void CyclePreset()
    {
        int index = IndexOfPreset(CurrentPresetName);
        ApplyPresetAt((index + 1) % PresetNames.Count);
    }

    private int IndexOfPreset(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return -1;

        for (int i = 0; i < PresetNames.Count; i++)
        {
            if (string.Equals(PresetNames[i], name, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    /// <summary>Ctrl+Shift+B: toggles between 0% (floating text) and the last non-zero opacity.</summary>
    public void ToggleStealth()
    {
        if (Current.BackgroundOpacity <= 0)
        {
            Current.BackgroundOpacity = Math.Clamp(_lastNonZeroOpacity, 1, 95);
        }
        else
        {
            _lastNonZeroOpacity = Current.BackgroundOpacity;
            Current.BackgroundOpacity = 0;
        }

        Save();
        Changed?.Invoke();
    }

    /// <summary>Re-derives the color slots from the live theme skin when "Match App Skin" is active.</summary>
    public void RefreshMatchSkin()
    {
        if (!string.Equals(CurrentPresetName, OverlaySettings.MatchSkinPresetName, StringComparison.OrdinalIgnoreCase))
            return;

        ApplyMatchSkinColors(Current);
        Changed?.Invoke();
    }

    private void ApplyPresetAt(int index)
    {
        OverlaySettings preset = OverlaySettings.BuiltInPresets[index];
        OverlaySettings copy = preset.Clone();
        copy.Name = preset.Name;

        if (string.Equals(preset.Name, OverlaySettings.MatchSkinPresetName, StringComparison.OrdinalIgnoreCase))
            ApplyMatchSkinColors(copy);

        Current = copy;
        CurrentPresetName = copy.Name;
        Save();
        Changed?.Invoke();
    }

    private void ApplyMatchSkinColors(OverlaySettings target)
    {
        AppThemeSettings theme = _theme.Current;
        target.LabelColor = theme.SubtleText;
        target.ValueColor = theme.Normal;
        target.FpsColor = theme.Normal;
        target.HotColor = theme.Hot;
        target.CardTint = theme.CardBackground;
    }
}