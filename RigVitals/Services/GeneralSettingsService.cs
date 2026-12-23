using System.IO;
using System.Text.Json;
using RigVitals.Models;

namespace RigVitals.Services;

/// <summary>
/// Owns the active <see cref="AppGeneralSettings"/>, persists it to
/// %LocalAppData%\RigVitals\general.json, and raises <see cref="Changed"/>
/// on every mutation so the settings UI stays in sync.
/// </summary>
public sealed class GeneralSettingsService
{
    private static readonly string SettingsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RigVitals");
    private static readonly string SettingsFilePath = Path.Combine(SettingsDirectory, "general.json");

    private readonly string _settingsFilePath;

    /// <summary>Raised after the active general settings change (any mutation path).</summary>
    public event Action? Changed;

    public AppGeneralSettings Current { get; private set; } = new();

    public GeneralSettingsService(string? settingsFilePath = null)
    {
        _settingsFilePath = settingsFilePath ?? SettingsFilePath;
    }

    /// <summary>Loads the persisted general file, if any. Corrupt files fall back to the defaults.</summary>
    public void Load()
    {
        try
        {
            if (!File.Exists(_settingsFilePath))
                return;

            AppGeneralSettings? state = JsonSerializer.Deserialize<AppGeneralSettings>(File.ReadAllText(_settingsFilePath));
            if (state == null)
                return;

            state.PollIntervalMs = Math.Clamp(state.PollIntervalMs,
                AppGeneralSettings.MinPollIntervalMs, AppGeneralSettings.MaxPollIntervalMs);
            state.FpsPeriodMs = Math.Clamp(state.FpsPeriodMs,
                AppGeneralSettings.MinFpsPeriodMs, AppGeneralSettings.MaxFpsPeriodMs);
            if (!Enum.IsDefined(state.OverlayCorner))
                state.OverlayCorner = OverlayCorner.TopRight;

            Current = state;
        }
        catch (Exception)
        {
            // Unreadable or corrupt file — keep the defaults.
        }
    }

    /// <summary>Persists the active general settings.</summary>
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
            // Persistence is best-effort; the running session keeps the new values regardless.
        }
    }

    /// <summary>Mutates the live settings, persists, and notifies.</summary>
    public void Edit(Action<AppGeneralSettings> mutate)
    {
        mutate(Current);
        Save();
        Changed?.Invoke();
    }
}