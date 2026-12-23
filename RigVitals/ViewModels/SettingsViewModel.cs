using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RigVitals.Models;
using RigVitals.Services;

namespace RigVitals.ViewModels;

/// <summary>
/// Settings view-model: polling, overlay HUD, FPS monitoring, CSV logging, startup
/// behaviour, and the appearance/skin editor. General settings (poll interval, FPS
/// period, overlay corner, auto-tracking, start-minimized-to-tray) are persisted to
/// %LocalAppData%\RigVitals\general.json by <see cref="GeneralSettingsService"/>;
/// the active theme is persisted to %LocalAppData%\RigVitals\theme.json by
/// <see cref="ThemeService"/>; the logon task is managed via schtasks.exe.
/// Changes are forwarded to the App wiring layer via events.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ThemeService _theme;
    private readonly OverlaySettingsService _overlaySettings;
    private readonly GeneralSettingsService _generalSettings;
    private readonly StartupTaskService _startupTask;

    /// <summary>Guard: suppresses the live-edit pipeline while syncing fields from the theme service.</summary>
    private bool _syncingTheme;

    /// <summary>Guard: suppresses the overlay live-edit pipeline while syncing from the overlay service.</summary>
    private bool _syncingOverlaySettings;

    /// <summary>Guard: suppresses the general-settings live-edit pipeline while syncing from the service.</summary>
    private bool _syncingGeneralSettings;

    /// <summary>Guard: suppresses the logon-task pipeline while syncing the checkbox from schtasks state.</summary>
    private bool _syncingLaunchAtLogin;

    public SettingsViewModel(ThemeService theme, OverlaySettingsService overlaySettings,
        GeneralSettingsService generalSettings, StartupTaskService startupTask)
    {
        _theme = theme;
        _overlaySettings = overlaySettings;
        _generalSettings = generalSettings;
        _startupTask = startupTask;
        ThemePresets = new ObservableCollection<AppThemeSettings>(theme.AllPresets);
        ThemeSlots = new ObservableCollection<ThemeSlotRow>();
        _theme.ThemeChanged += OnThemeServiceChanged;
        LoadFromTheme(theme.Current);
        BuildSlotRows();
        _overlaySettings.Changed += OnOverlaySettingsChanged;
        LoadFromOverlaySettings();
        _generalSettings.Changed += OnGeneralSettingsChanged;
        LoadLaunchAtLogin();
    }

    public int[] IntervalOptions { get; } = [500, 1000, 2000];

    public int[] FpsPeriodOptions { get; } = [500, 1000, 2000];

    public OverlayCorner[] CornerOptions { get; } =
        [OverlayCorner.TopRight, OverlayCorner.TopLeft, OverlayCorner.BottomRight, OverlayCorner.BottomLeft];

    /// <summary>Built-in skins followed by user-saved custom ones — the preset picker source.</summary>
    public ObservableCollection<AppThemeSettings> ThemePresets { get; }

    /// <summary>
    /// The 21 editable color slots, projected live from the observable fields so the
    /// swatch grid always shows the current value.
    /// </summary>
    public ObservableCollection<ThemeSlotRow> ThemeSlots { get; }

    /// <summary>Corner-radius choices for the selector; values used by presets are appended.</summary>
    public ObservableCollection<double> CornerRadiusOptions { get; } = [0, 4, 10];

    [ObservableProperty]
    private int _pollIntervalMs = 1000;

    [ObservableProperty]
    private bool _overlayEnabled;

    [ObservableProperty]
    private bool _loggingEnabled;

    [ObservableProperty]
    private OverlayCorner _overlayCorner = OverlayCorner.TopRight;

    [ObservableProperty]
    private string? _logFilePath;

    [ObservableProperty]
    private string? _fpsTargetProcess;

    [ObservableProperty]
    private int _fpsPeriodMs = 1000;

    /// <summary>When true, the FPS target automatically follows the foreground window.</summary>
    [ObservableProperty]
    private bool _autoTrackForeground = true;

    /// <summary>Human-readable status of automatic foreground tracking (set by the App wiring layer).</summary>
    [ObservableProperty]
    private string _autoTrackStatus = "Auto-tracking off";

    // ---- Startup behaviour (persisted via GeneralSettingsService; the logon task via schtasks) ----

    /// <summary>When true, the app starts minimized to the tray icon instead of showing the main window.</summary>
    [ObservableProperty]
    private bool _startMinimizedToTray;

    /// <summary>When true, a Windows scheduled task launches RigVitals at user logon.</summary>
    [ObservableProperty]
    private bool _launchAtLogin;

    /// <summary>Transient feedback for the logon-task checkbox (null = no message).</summary>
    [ObservableProperty]
    private string? _startupStatusMessage;

    // ---- Overlay HUD styling (persisted to %LocalAppData%\RigVitals\overlay.json) ----

    /// <summary>Built-in overlay styling preset names — the picker source.</summary>
    public IReadOnlyList<string> OverlayPresetNames => _overlaySettings.PresetNames;

    /// <summary>Card background opacity, 0–95% (0 = fully transparent "floating text" mode).</summary>
    [ObservableProperty]
    private int _overlayBackgroundOpacity;

    /// <summary>Base font size for the overlay HUD (8–32).</summary>
    [ObservableProperty]
    private int _overlayTextScale = 14;

    /// <summary>When true, overlay text gets a drop shadow for legibility on any background.</summary>
    [ObservableProperty]
    private bool _overlayTextShadow = true;

    /// <summary>When true, the overlay shows the hotkey legend footer.</summary>
    [ObservableProperty]
    private bool _overlayShowFooterHint;

    /// <summary>The overlay styling preset highlighted in the picker (null = custom).</summary>
    [ObservableProperty]
    private string? _selectedOverlayPreset;

    partial void OnOverlayBackgroundOpacityChanged(int value) => PushOverlayEdit(s => s.BackgroundOpacity = value);

    partial void OnOverlayTextScaleChanged(int value) => PushOverlayEdit(s => s.TextScale = value);

    partial void OnOverlayTextShadowChanged(bool value) => PushOverlayEdit(s => s.TextShadow = value);

    partial void OnOverlayShowFooterHintChanged(bool value) => PushOverlayEdit(s => s.ShowFooterHint = value);

    partial void OnSelectedOverlayPresetChanged(string? value)
    {
        if (_syncingOverlaySettings || value == null)
            return;
        _overlaySettings.ApplyPreset(value);
    }

    // ---- Theme editing surface (mirrors the AppThemeSettings slots; every edit previews live) ----

    /// <summary>The preset card highlighted in the picker.</summary>
    [ObservableProperty]
    private AppThemeSettings? _selectedThemePreset;

    [ObservableProperty]
    private double _themeCornerRadius;

    [ObservableProperty]
    private string _windowBackground = string.Empty;

    [ObservableProperty]
    private string _panelBackground = string.Empty;

    [ObservableProperty]
    private string _cardBackground = string.Empty;

    [ObservableProperty]
    private string _cardBorder = string.Empty;

    [ObservableProperty]
    private string _rowAlternate = string.Empty;

    [ObservableProperty]
    private string _inputBackground = string.Empty;

    [ObservableProperty]
    private string _inputBorder = string.Empty;

    [ObservableProperty]
    private string _inputHover = string.Empty;

    [ObservableProperty]
    private string _text = string.Empty;

    [ObservableProperty]
    private string _subtleText = string.Empty;

    [ObservableProperty]
    private string _accent = string.Empty;

    [ObservableProperty]
    private string _accentHover = string.Empty;

    [ObservableProperty]
    private string _normal = string.Empty;

    [ObservableProperty]
    private string _warm = string.Empty;

    [ObservableProperty]
    private string _hot = string.Empty;

    [ObservableProperty]
    private string _critical = string.Empty;

    [ObservableProperty]
    private string _bannerBackground = string.Empty;

    [ObservableProperty]
    private string _series1 = string.Empty;

    [ObservableProperty]
    private string _series2 = string.Empty;

    [ObservableProperty]
    private string _series3 = string.Empty;

    [ObservableProperty]
    private string _series4 = string.Empty;

    /// <summary>Name for the next custom skin saved via <see cref="SaveSkinCommand"/>.</summary>
    [ObservableProperty]
    private string _skinName = string.Empty;

    /// <summary>Validation message for invalid color input or a missing skin name (null = all good).</summary>
    [ObservableProperty]
    private string? _themeValidationMessage;

    public event Action<int>? IntervalChanged;

    public event Action<bool>? OverlayVisibilityChanged;

    public event Action<OverlayCorner>? OverlayCornerChanged;

    public event Action<bool>? LoggingChanged;

    /// <summary>Raised when the FPS target process name changes (empty = disabled).</summary>
    public event Action<string>? FpsTargetChanged;

    /// <summary>Raised when the FPS sampling period changes.</summary>
    public event Action<int>? FpsPeriodChanged;

    /// <summary>Raised when automatic foreground-window tracking is toggled.</summary>
    public event Action<bool>? AutoTrackForegroundChanged;

    partial void OnPollIntervalMsChanged(int value)
    {
        PushGeneralEdit(s => s.PollIntervalMs = value);
        IntervalChanged?.Invoke(value);
    }

    partial void OnOverlayEnabledChanged(bool value) => OverlayVisibilityChanged?.Invoke(value);

    partial void OnOverlayCornerChanged(OverlayCorner value)
    {
        PushGeneralEdit(s => s.OverlayCorner = value);
        OverlayCornerChanged?.Invoke(value);
    }

    partial void OnLoggingEnabledChanged(bool value) => LoggingChanged?.Invoke(value);

    partial void OnFpsTargetProcessChanged(string? value) => FpsTargetChanged?.Invoke(value ?? string.Empty);

    partial void OnFpsPeriodMsChanged(int value)
    {
        PushGeneralEdit(s => s.FpsPeriodMs = value);
        FpsPeriodChanged?.Invoke(value);
    }

    partial void OnAutoTrackForegroundChanged(bool value)
    {
        PushGeneralEdit(s => s.AutoTrackForeground = value);
        AutoTrackForegroundChanged?.Invoke(value);
    }

    partial void OnStartMinimizedToTrayChanged(bool value) =>
        PushGeneralEdit(s => s.StartMinimizedToTray = value);

    partial void OnLaunchAtLoginChanged(bool value)
    {
        if (_syncingLaunchAtLogin)
            return;

        bool ok = value ? _startupTask.TryEnable() : _startupTask.TryDisable();
        if (ok)
        {
            StartupStatusMessage = null;
            return;
        }

        // schtasks failed (e.g. access denied) — revert the checkbox to the real state.
        _syncingLaunchAtLogin = true;
        try
        {
            LaunchAtLogin = !value;
        }
        finally
        {
            _syncingLaunchAtLogin = false;
        }

        StartupStatusMessage = value
            ? "Could not register the logon task — try running RigVitals as administrator."
            : "Could not remove the logon task — try running RigVitals as administrator.";
    }

    partial void OnSelectedThemePresetChanged(AppThemeSettings? value)
    {
        if (_syncingTheme || value == null)
            return;
        _theme.ApplyByName(value.Name);
    }

    partial void OnThemeCornerRadiusChanged(double value) => OnThemeFieldEdited();

    // Every editable color slot funnels into the same live-edit pipeline.
    partial void OnWindowBackgroundChanged(string value) => OnThemeFieldEdited();
    partial void OnPanelBackgroundChanged(string value) => OnThemeFieldEdited();
    partial void OnCardBackgroundChanged(string value) => OnThemeFieldEdited();
    partial void OnCardBorderChanged(string value) => OnThemeFieldEdited();
    partial void OnRowAlternateChanged(string value) => OnThemeFieldEdited();
    partial void OnInputBackgroundChanged(string value) => OnThemeFieldEdited();
    partial void OnInputBorderChanged(string value) => OnThemeFieldEdited();
    partial void OnInputHoverChanged(string value) => OnThemeFieldEdited();
    partial void OnTextChanged(string value) => OnThemeFieldEdited();
    partial void OnSubtleTextChanged(string value) => OnThemeFieldEdited();
    partial void OnAccentChanged(string value) => OnThemeFieldEdited();
    partial void OnAccentHoverChanged(string value) => OnThemeFieldEdited();
    partial void OnNormalChanged(string value) => OnThemeFieldEdited();
    partial void OnWarmChanged(string value) => OnThemeFieldEdited();
    partial void OnHotChanged(string value) => OnThemeFieldEdited();
    partial void OnCriticalChanged(string value) => OnThemeFieldEdited();
    partial void OnBannerBackgroundChanged(string value) => OnThemeFieldEdited();
    partial void OnSeries1Changed(string value) => OnThemeFieldEdited();
    partial void OnSeries2Changed(string value) => OnThemeFieldEdited();
    partial void OnSeries3Changed(string value) => OnThemeFieldEdited();
    partial void OnSeries4Changed(string value) => OnThemeFieldEdited();

    // ---- Theme pipeline ----

    private void OnThemeServiceChanged(AppThemeSettings theme) => LoadFromTheme(theme);

    // ---- Overlay styling pipeline ----

    private void OnOverlaySettingsChanged() => LoadFromOverlaySettings();

    /// <summary>Forwards an edit to the overlay service unless we are syncing from it.</summary>
    private void PushOverlayEdit(Action<OverlaySettings> edit)
    {
        if (_syncingOverlaySettings)
            return;
        _overlaySettings.Edit(edit);
    }

    /// <summary>Syncs the editable overlay fields from the service (guarded against re-entry).</summary>
    private void LoadFromOverlaySettings()
    {
        _syncingOverlaySettings = true;
        try
        {
            OverlaySettings settings = _overlaySettings.Current;
            OverlayBackgroundOpacity = settings.BackgroundOpacity;
            OverlayTextScale = settings.TextScale;
            OverlayTextShadow = settings.TextShadow;
            OverlayShowFooterHint = settings.ShowFooterHint;
            SelectedOverlayPreset = _overlaySettings.CurrentPresetName;
        }
        finally
        {
            _syncingOverlaySettings = false;
        }
    }

    // ---- General settings pipeline ----

    /// <summary>
    /// Loads the persisted general settings (poll interval, FPS period, overlay corner,
    /// foreground auto-tracking, start-minimized-to-tray) and pushes them into the bound
    /// controls. Called once from App.OnStartup after the event wiring is in place, so
    /// every load fires the same change events the live controls would.
    /// </summary>
    public void LoadPersistedGeneralSettings()
    {
        _generalSettings.Load();

        // Setting each observable property routes through the *_Changed partials, which
        // persist via PushGeneralEdit and raise the events that drive the monitors.
        PollIntervalMs = _generalSettings.Current.PollIntervalMs;
        FpsPeriodMs = _generalSettings.Current.FpsPeriodMs;
        OverlayCorner = _generalSettings.Current.OverlayCorner;
        AutoTrackForeground = _generalSettings.Current.AutoTrackForeground;
        StartMinimizedToTray = _generalSettings.Current.StartMinimizedToTray;
    }

    /// <summary>Syncs the logon-task checkbox from the real schtasks state (guarded against re-entry).</summary>
    private void LoadLaunchAtLogin()
    {
        _syncingLaunchAtLogin = true;
        try
        {
            LaunchAtLogin = _startupTask.IsEnabled;
        }
        finally
        {
            _syncingLaunchAtLogin = false;
        }
    }

    private void OnGeneralSettingsChanged()
    {
        if (_syncingGeneralSettings)
            return;

        _syncingGeneralSettings = true;
        try
        {
            PollIntervalMs = _generalSettings.Current.PollIntervalMs;
            FpsPeriodMs = _generalSettings.Current.FpsPeriodMs;
            OverlayCorner = _generalSettings.Current.OverlayCorner;
            AutoTrackForeground = _generalSettings.Current.AutoTrackForeground;
            StartMinimizedToTray = _generalSettings.Current.StartMinimizedToTray;
        }
        finally
        {
            _syncingGeneralSettings = false;
        }
    }

    /// <summary>Forwards an edit to the general settings service unless we are syncing from it.</summary>
    private void PushGeneralEdit(Action<AppGeneralSettings> mutate)
    {
        if (_syncingGeneralSettings)
            return;

        _syncingGeneralSettings = true;
        try
        {
            _generalSettings.Edit(mutate);
        }
        finally
        {
            _syncingGeneralSettings = false;
        }
    }

    /// <summary>Any editable field changed: rebuild the candidate theme and apply it live.</summary>
    private void OnThemeFieldEdited()
    {
        if (_syncingTheme)
            return;

        AppThemeSettings candidate = BuildCandidate(_theme.Current.Clone());
        ThemeValidationMessage = Validate(candidate);
        _theme.Apply(candidate);
    }

    /// <summary>Syncs the editable fields from the applied theme (guarded against re-entry).</summary>
    private void LoadFromTheme(AppThemeSettings theme)
    {
        _syncingTheme = true;
        try
        {
            ThemeCornerRadius = theme.CornerRadius;
            WindowBackground = theme.WindowBackground;
            PanelBackground = theme.PanelBackground;
            CardBackground = theme.CardBackground;
            CardBorder = theme.CardBorder;
            RowAlternate = theme.RowAlternate;
            InputBackground = theme.InputBackground;
            InputBorder = theme.InputBorder;
            InputHover = theme.InputHover;
            Text = theme.Text;
            SubtleText = theme.SubtleText;
            Accent = theme.Accent;
            AccentHover = theme.AccentHover;
            Normal = theme.Normal;
            Warm = theme.Warm;
            Hot = theme.Hot;
            Critical = theme.Critical;
            BannerBackground = theme.BannerBackground;
            Series1 = theme.Series1;
            Series2 = theme.Series2;
            Series3 = theme.Series3;
            Series4 = theme.Series4;
            ThemeValidationMessage = null;
            SelectedThemePreset = ThemePresets.FirstOrDefault(t =>
                string.Equals(t.Name, theme.Name, StringComparison.OrdinalIgnoreCase));
            EnsureCornerRadiusOption(theme.CornerRadius);
            foreach (ThemeSlotRow row in ThemeSlots)
                row.Refresh();
        }
        finally
        {
            _syncingTheme = false;
        }
    }

    /// <summary>Overlays the current editable field values onto a theme copy.</summary>
    private AppThemeSettings BuildCandidate(AppThemeSettings candidate)
    {
        candidate.WindowBackground = WindowBackground;
        candidate.PanelBackground = PanelBackground;
        candidate.CardBackground = CardBackground;
        candidate.CardBorder = CardBorder;
        candidate.RowAlternate = RowAlternate;
        candidate.InputBackground = InputBackground;
        candidate.InputBorder = InputBorder;
        candidate.InputHover = InputHover;
        candidate.Text = Text;
        candidate.SubtleText = SubtleText;
        candidate.Accent = Accent;
        candidate.AccentHover = AccentHover;
        candidate.Normal = Normal;
        candidate.Warm = Warm;
        candidate.Hot = Hot;
        candidate.Critical = Critical;
        candidate.BannerBackground = BannerBackground;
        candidate.Series1 = Series1;
        candidate.Series2 = Series2;
        candidate.Series3 = Series3;
        candidate.Series4 = Series4;
        candidate.CornerRadius = ThemeCornerRadius;
        return candidate;
    }

    /// <summary>Returns a user-facing message when any slot fails to parse, else null.</summary>
    private static string? Validate(AppThemeSettings theme)
    {
        (string Label, string Value)[] slots =
        [
            ("Window background", theme.WindowBackground),
            ("Panel background", theme.PanelBackground),
            ("Card background", theme.CardBackground),
            ("Card border", theme.CardBorder),
            ("Row alternate", theme.RowAlternate),
            ("Input background", theme.InputBackground),
            ("Input border", theme.InputBorder),
            ("Input hover", theme.InputHover),
            ("Text", theme.Text),
            ("Subtle text", theme.SubtleText),
            ("Accent", theme.Accent),
            ("Accent hover", theme.AccentHover),
            ("Normal", theme.Normal),
            ("Warm", theme.Warm),
            ("Hot", theme.Hot),
            ("Critical", theme.Critical),
            ("Banner background", theme.BannerBackground),
            ("Series 1", theme.Series1),
            ("Series 2", theme.Series2),
            ("Series 3", theme.Series3),
            ("Series 4", theme.Series4),
        ];

        foreach ((string label, string value) in slots)
        {
            if (!ThemeService.TryParseColor(value, out _))
                return $"\"{value}\" is not a valid color for {label} — expected #RRGGBB.";
        }
        return null;
    }

    /// <summary>Keeps the combo in sync when a preset uses a radius outside the standard options.</summary>
    private void EnsureCornerRadiusOption(double value)
    {
        if (CornerRadiusOptions.Contains(value))
            return;

        int index = CornerRadiusOptions.Count;
        while (index > 0 && CornerRadiusOptions[index - 1] > value)
            index--;
        CornerRadiusOptions.Insert(index, value);
    }

    /// <summary>Mirrors newly saved custom skins into the picker collection (matched by name).</summary>
    private void SyncPresetList()
    {
        foreach (AppThemeSettings preset in _theme.AllPresets)
        {
            int index = -1;
            for (int i = 0; i < ThemePresets.Count; i++)
            {
                if (string.Equals(ThemePresets[i].Name, preset.Name, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }

            if (index < 0)
                ThemePresets.Add(preset);
            else if (!ReferenceEquals(ThemePresets[index], preset))
                ThemePresets[index] = preset;
        }
    }

    // ---- Theme commands ----

    /// <summary>Saves the currently edited colors as a custom skin (matched/replaced by name).</summary>
    [RelayCommand]
    private void SaveSkin()
    {
        AppThemeSettings candidate = BuildCandidate(_theme.Current.Clone());
        string? error = Validate(candidate);
        if (error == null && string.IsNullOrWhiteSpace(SkinName))
            error = "Enter a name for the custom skin before saving.";
        ThemeValidationMessage = error;
        if (error != null)
            return;

        candidate.Name = SkinName.Trim();
        _theme.SaveCustomPreset(candidate);
        SyncPresetList();
    }

    /// <summary>Restores the shipped default skin and persists the choice.</summary>
    [RelayCommand]
    private void ResetTheme() => _theme.ResetToDefault();

    // ---- Swatch grid projection ----

    /// <summary>
    /// Builds one row per editable color slot. Each row's value is read/written through
    /// the observable properties so typing in the grid previews live.
    /// </summary>
    private void BuildSlotRows()
    {
        ThemeSlots.Clear();
        ThemeSlots.Add(new ThemeSlotRow("Window background", () => WindowBackground, v => WindowBackground = v));
        ThemeSlots.Add(new ThemeSlotRow("Panel background", () => PanelBackground, v => PanelBackground = v));
        ThemeSlots.Add(new ThemeSlotRow("Card background", () => CardBackground, v => CardBackground = v));
        ThemeSlots.Add(new ThemeSlotRow("Card border", () => CardBorder, v => CardBorder = v));
        ThemeSlots.Add(new ThemeSlotRow("Row alternate", () => RowAlternate, v => RowAlternate = v));
        ThemeSlots.Add(new ThemeSlotRow("Input background", () => InputBackground, v => InputBackground = v));
        ThemeSlots.Add(new ThemeSlotRow("Input border", () => InputBorder, v => InputBorder = v));
        ThemeSlots.Add(new ThemeSlotRow("Input hover", () => InputHover, v => InputHover = v));
        ThemeSlots.Add(new ThemeSlotRow("Text", () => Text, v => Text = v));
        ThemeSlots.Add(new ThemeSlotRow("Subtle text", () => SubtleText, v => SubtleText = v));
        ThemeSlots.Add(new ThemeSlotRow("Accent", () => Accent, v => Accent = v));
        ThemeSlots.Add(new ThemeSlotRow("Accent hover", () => AccentHover, v => AccentHover = v));
        ThemeSlots.Add(new ThemeSlotRow("Normal", () => Normal, v => Normal = v));
        ThemeSlots.Add(new ThemeSlotRow("Warm", () => Warm, v => Warm = v));
        ThemeSlots.Add(new ThemeSlotRow("Hot", () => Hot, v => Hot = v));
        ThemeSlots.Add(new ThemeSlotRow("Critical", () => Critical, v => Critical = v));
        ThemeSlots.Add(new ThemeSlotRow("Banner background", () => BannerBackground, v => BannerBackground = v));
        ThemeSlots.Add(new ThemeSlotRow("Series 1", () => Series1, v => Series1 = v));
        ThemeSlots.Add(new ThemeSlotRow("Series 2", () => Series2, v => Series2 = v));
        ThemeSlots.Add(new ThemeSlotRow("Series 3", () => Series3, v => Series3 = v));
        ThemeSlots.Add(new ThemeSlotRow("Series 4", () => Series4, v => Series4 = v));
    }
}

/// <summary>One editable color slot in the swatch grid; proxies the VM's observable property.</summary>
public sealed class ThemeSlotRow(string label, Func<string> get, Action<string> set) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Label { get; } = label;

    public string Value
    {
        get => get();
        set
        {
            set(value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
        }
    }

    /// <summary>Pushes the current underlying value to any bound swatches (used after a preset load).</summary>
    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
}