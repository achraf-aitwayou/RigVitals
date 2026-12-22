using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RigVitals.Models;

namespace RigVitals.ViewModels;

/// <summary>
/// Shell view-model: navigation between sections, the PawnIO/driver banner, and
/// fan-out of every <see cref="MonitorSnapshot"/> to the section view-models.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    public DashboardViewModel Dashboard { get; }

    public GraphsViewModel Graphs { get; }

    public ProcessViewModel Processes { get; }

    public SettingsViewModel Settings { get; }

    public OverlayViewModel Overlay { get; }

    [ObservableProperty]
    private object? _currentView;

    [ObservableProperty]
    private bool _isBannerVisible;

    [ObservableProperty]
    private string _bannerMessage = string.Empty;

    [ObservableProperty]
    private string _statusText = "Waiting for first snapshot…";

    private int _lastSensorCount;
    private int _lastProcessCount;
    private int _lastFpsSamples;

    public MainViewModel(
        DashboardViewModel dashboard,
        GraphsViewModel graphs,
        ProcessViewModel processes,
        SettingsViewModel settings,
        OverlayViewModel overlay)
    {
        Dashboard = dashboard;
        Graphs = graphs;
        Processes = processes;
        Settings = settings;
        Overlay = overlay;
        CurrentView = dashboard;

        settings.IntervalChanged += _ => RefreshStatus();
        settings.OverlayVisibilityChanged += _ => RefreshStatus();
        settings.LoggingChanged += _ => RefreshStatus();
    }

    /// <summary>Called on the UI thread for every snapshot.</summary>
    public void ApplySnapshot(MonitorSnapshot snapshot)
    {
        Dashboard.Apply(snapshot);
        Graphs.Apply(snapshot);
        Processes.Apply(snapshot);
        Overlay.Apply(snapshot);

        _lastSensorCount = snapshot.Sensors.Count;
        _lastProcessCount = snapshot.Processes.Count;
        RefreshStatus();

        if (snapshot.DriverIssue && !IsBannerVisible)
            ShowBanner(snapshot.DriverIssueMessage ?? "Sensor coverage incomplete.");
    }

    /// <summary>Called on the UI thread for every FPS sample.</summary>
    public void ApplyFps(double? fps)
    {
        Dashboard.ApplyFps(fps);
        Overlay.Apply(Dashboard.Fps);
        _lastFpsSamples = Dashboard.Fps.SampleCount;
        RefreshStatus();
    }

    /// <summary>Clears FPS statistics when the tracked process changes (UI thread).</summary>
    public void ResetFps()
    {
        Dashboard.ResetFps();
        _lastFpsSamples = 0;
        RefreshStatus();
    }

    private void RefreshStatus() => StatusText =
        $"Poll: {Settings.PollIntervalMs} ms • Sensors: {_lastSensorCount} • Processes: {_lastProcessCount} • " +
        $"FPS samples: {_lastFpsSamples} • " +
        $"Overlay: {(Settings.OverlayEnabled ? "on" : "off")} • Logging: {(Settings.LoggingEnabled ? "on" : "off")} • " +
        "Ctrl+Shift+O toggles overlay • Close hides to tray";

    public void ShowBanner(string message)
    {
        BannerMessage = message;
        IsBannerVisible = true;
    }

    [RelayCommand]
    private void Navigate(object? parameter)
    {
        CurrentView = parameter?.ToString() switch
        {
            "Dashboard" => Dashboard,
            "Graphs" => Graphs,
            "Processes" => Processes,
            "Settings" => Settings,
            _ => CurrentView,
        };
    }

    [RelayCommand]
    private void CopyBanner()
    {
        try
        {
            Clipboard.SetText(BannerMessage);
        }
        catch
        {
            // Clipboard can fail while another app holds it; not fatal.
        }
    }

    [RelayCommand]
    private void DismissBanner() => IsBannerVisible = false;
}