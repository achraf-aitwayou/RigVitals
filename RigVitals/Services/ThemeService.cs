using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using RigVitals.Models;

namespace RigVitals.Services;

/// <summary>
/// Owns the active <see cref="AppThemeSettings"/>, persists it to
/// %LocalAppData%\RigVitals\theme.json, and applies it live by replacing the
/// entries in <see cref="Application.Resources"/> with brand-new frozen
/// <see cref="SolidColorBrush"/> instances. Brushes loaded from compiled XAML
/// (Themes/Dark.xaml) are frozen, so they must never be mutated in place;
/// replacing the dictionary entry is what keeps live theme switching working.
/// XAML consumers reference theme brushes via DynamicResource so replacements
/// propagate without a restart.
/// </summary>
public sealed class ThemeService
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RigVitals");
    private static readonly string SettingsFilePath = Path.Combine(SettingsDirectory, "theme.json");

    /// <summary>Maps application resource keys to the theme slot that feeds them.</summary>
    private static readonly (string Key, Func<AppThemeSettings, string> Slot)[] SlotMap =
    {
        ("WindowBackgroundBrush", t => t.WindowBackground),
        ("PanelBackgroundBrush", t => t.PanelBackground),
        ("CardBackgroundBrush", t => t.CardBackground),
        ("CardBorderBrush", t => t.CardBorder),
        ("RowAlternateBrush", t => t.RowAlternate),
        ("InputBackgroundBrush", t => t.InputBackground),
        ("InputBorderBrush", t => t.InputBorder),
        ("InputHoverBrush", t => t.InputHover),
        ("TextBrush", t => t.Text),
        ("SubtleTextBrush", t => t.SubtleText),
        ("AccentBrush", t => t.Accent),
        ("AccentHoverBrush", t => t.AccentHover),
        ("NormalBrush", t => t.Normal),
        ("WarmBrush", t => t.Warm),
        ("HotBrush", t => t.Hot),
        ("CriticalBrush", t => t.Critical),
        ("BannerBackgroundBrush", t => t.BannerBackground),
        ("Series1Brush", t => t.Series1),
        ("Series2Brush", t => t.Series2),
        ("Series3Brush", t => t.Series3),
        ("Series4Brush", t => t.Series4),
    };

    private readonly List<AppThemeSettings> _custom = new();

    /// <summary>Raised after the active theme changes and resources have been mutated.</summary>
    public event Action<AppThemeSettings>? ThemeChanged;

    public AppThemeSettings Current { get; private set; } = AppThemeSettings.BuiltInPresets[0].Clone();

    /// <summary>User-saved custom skins (persisted alongside the active theme).</summary>
    public IReadOnlyList<AppThemeSettings> CustomPresets => _custom;

    /// <summary>Built-in presets followed by custom ones — the picker source.</summary>
    public IReadOnlyList<AppThemeSettings> AllPresets =>
        AppThemeSettings.BuiltInPresets.Concat(_custom).ToList();

    /// <summary>Loads the persisted theme file, if any. Corrupt files fall back to the default.</summary>
    public void Load()
    {
        try
        {
            if (!File.Exists(SettingsFilePath))
                return;

            PersistedState? state = JsonSerializer.Deserialize<PersistedState>(File.ReadAllText(SettingsFilePath));
            if (state == null)
                return;

            if (state.Custom != null)
                _custom.AddRange(state.Custom);

            Current = Resolve(state.Active) ?? Current;
        }
        catch (Exception)
        {
            // Unreadable or corrupt file — keep the built-in default.
        }
    }

    /// <summary>Persists the active theme name and the custom preset list.</summary>
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            var state = new PersistedState { Active = Current.Name, Custom = _custom.ToList() };
            File.WriteAllText(SettingsFilePath, JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception)
        {
            // Persistence is best-effort; the running session keeps the new theme regardless.
        }
    }

    /// <summary>Replaces the live resource brushes and raises <see cref="ThemeChanged"/>.</summary>
    public void Apply(AppThemeSettings theme)
    {
        Current = theme;

        ResourceDictionary? resources = Application.Current?.Resources;
        if (resources != null)
        {
            foreach ((string key, Func<AppThemeSettings, string> get) in SlotMap)
            {
                if (resources.Contains(key)
                    && TryParseColor(get(theme), out Color color))
                {
                    // Never mutate the frozen brushes from Themes/Dark.xaml in place —
                    // build a new frozen instance and replace the dictionary entry so
                    // every DynamicResource reference refreshes cleanly.
                    var newBrush = new SolidColorBrush(color);
                    newBrush.Freeze();
                    resources[key] = newBrush;
                }
            }

            // Value-type resource: consumers must reference it via DynamicResource to see updates.
            resources["AppCornerRadius"] = new CornerRadius(theme.CornerRadius);
        }

        ThemeChanged?.Invoke(theme);
    }
    /// <summary>Applies the named preset (built-in or custom) and persists the choice.</summary>
    public void ApplyByName(string name)
    {
        AppThemeSettings? theme = Resolve(name);
        if (theme == null)
            return;

        Apply(theme);
        Save();
    }

    /// <summary>Adds or replaces a custom skin (matched by name) and persists the list.</summary>
    public void SaveCustomPreset(AppThemeSettings theme)
    {
        AppThemeSettings copy = theme.Clone();
        int index = _custom.FindIndex(t => string.Equals(t.Name, copy.Name, StringComparison.OrdinalIgnoreCase));
        if (index >= 0)
            _custom[index] = copy;
        else
            _custom.Add(copy);
        Save();
    }

    /// <summary>Removes a custom skin by name. Built-in presets cannot be deleted.</summary>
    public void DeleteCustomPreset(string name)
    {
        int removed = _custom.RemoveAll(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        if (removed > 0)
            Save();
    }

    /// <summary>Restores the shipped default skin and persists it.</summary>
    public void ResetToDefault()
    {
        Apply(AppThemeSettings.BuiltInPresets[0].Clone());
        Save();
    }

    /// <summary>Finds a preset (built-in first, then custom) by name, case-insensitively.</summary>
    public AppThemeSettings? Resolve(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        foreach (AppThemeSettings preset in AllPresets)
        {
            if (string.Equals(preset.Name, name, StringComparison.OrdinalIgnoreCase))
                return preset.Clone();
        }
        return null;
    }

    /// <summary>Parses "#RGB", "#RRGGBB", or "#AARRGGBB" into a WPF color.</summary>
    public static bool TryParseColor(string? hex, out Color color)
    {
        color = Colors.Transparent;
        if (string.IsNullOrWhiteSpace(hex))
            return false;

        try
        {
            if (ColorConverter.ConvertFromString(hex.Trim()) is Color parsed)
            {
                color = parsed;
                return true;
            }
        }
        catch (FormatException)
        {
            // Not a color string — caller keeps the previous value.
        }
        return false;
    }

    /// <summary>On-disk shape of theme.json.</summary>
    private sealed class PersistedState
    {
        public string? Active { get; set; }
        public List<AppThemeSettings>? Custom { get; set; }
    }
}