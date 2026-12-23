using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using LibreHardwareMonitor.Hardware;
using RigVitals.Models;
using RigVitals.Services;
using RigVitals.ViewModels;

namespace RigVitals;

/// <summary>
/// Composition root: creates the services, wires events between the polling thread and
/// the UI thread, owns the tray icon, the overlay window, and the shutdown sequence.
/// </summary>
public partial class App : Application
{
    private HardwareMonitorService _monitor = null!;
    private SessionLoggerService _logger = null!;
    private FpsMonitorService _fps = null!;
    private OverlaySettingsService _overlaySettings = null!;
    private GeneralSettingsService _generalSettings = null!;
    private StartupTaskService _startupTask = null!;
    private TrayIconService _tray = null!;
    private OverlayWindow? _overlay;
    private MainWindow _mainWindow = null!;
    private MainViewModel _main = null!;
    private OverlayViewModel _overlayVm = null!;
    private bool _syncingOverlaySetting;
    private bool _syncingFpsTarget;
    private DispatcherTimer? _foregroundTimer;
    private uint _trackedFpsPid;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Exit is explicit (tray menu) — closing the main window only hides it.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _monitor = new HardwareMonitorService();
        _logger = new SessionLoggerService();
        _fps = new FpsMonitorService();

        // Theme: load any persisted skin, then create the view-models. The theme service
        // owns the active AppThemeSettings; the SettingsViewModel edits it live.
        ThemeService theme = new();
        theme.Load();

        // Overlay HUD styling: load persisted overlay.json, then keep the overlay VM
        // and the settings UI in sync on every mutation (including hotkey-driven ones).
        _overlaySettings = new OverlaySettingsService(theme);
        _overlaySettings.Load();
        _overlaySettings.Changed += () => _overlayVm.ApplyOverlaySettings(_overlaySettings.Current);

        // General settings: load persisted general.json (poll interval, FPS period,
        // overlay corner, auto-tracking, start-minimized-to-tray). The logon-task
        // state is queried by the settings view-model at construction.
        _generalSettings = new GeneralSettingsService();
        _generalSettings.Load();
        _startupTask = new StartupTaskService();

        _overlayVm = new OverlayViewModel();
        _overlayVm.ApplyOverlaySettings(_overlaySettings.Current);
        _main = new MainViewModel(
            new DashboardViewModel(),
            new GraphsViewModel(),
            new ProcessViewModel(),
            new SettingsViewModel(theme, _overlaySettings, _generalSettings, _startupTask),
            _overlayVm);

        // Push the loaded theme into the live resource brushes and the strip charts.
        theme.ThemeChanged += _main.Graphs.ApplyTheme;
        theme.ThemeChanged += _ => _overlaySettings.RefreshMatchSkin();
        theme.Apply(theme.Current);

        _mainWindow = new MainWindow { DataContext = _main };
        _mainWindow.OverlayHotkeyPressed += ToggleOverlay;
        _mainWindow.StealthHotkeyPressed += () => _overlaySettings.ToggleStealth();
        _mainWindow.CyclePresetHotkeyPressed += () => _overlaySettings.CyclePreset();
        _mainWindow.TrayMessageReceived += message => _tray.HandleTrayMessage(message);

        _tray = new TrayIconService();
        _tray.ShowRequested += RestoreMainWindow;
        _tray.ToggleOverlayRequested += ToggleOverlay;
        _tray.ExitRequested += ShutdownApp;

        _monitor.SnapshotReady += OnSnapshotFromPollThread;
        _monitor.FatalError += message => Dispatcher.BeginInvoke(
            DispatcherPriority.Background,
            new Action(() => _main.ShowBanner("Hardware backend error: " + message)));

        _main.Settings.IntervalChanged += OnIntervalChanged;
        _main.Settings.OverlayVisibilityChanged += OnOverlaySettingChanged;
        _main.Settings.OverlayCornerChanged += corner => PositionOverlay(corner);
        _main.Settings.LoggingChanged += OnLoggingChanged;
        _main.Settings.FpsTargetChanged += OnFpsTargetChanged;
        _main.Settings.FpsPeriodChanged += OnFpsPeriodChanged;
        _main.Settings.AutoTrackForegroundChanged += OnAutoTrackForegroundChanged;
        _fps.FpsReady += OnFpsSampleFromTraceThread;
        _fps.FatalError += message => Dispatcher.BeginInvoke(
            DispatcherPriority.Background,
            new Action(() => _main.ShowBanner("FPS monitoring: " + message)));
        _logger.LogError += message => _main.ShowBanner("CSV logging stopped: " + message);

        // Apply the persisted general settings — the load fires the change events wired
        // above, which push the values into the monitors and the overlay.
        _main.Settings.LoadPersistedGeneralSettings();

        _monitor.Start();
        _mainWindow.Show();
        _tray.Install(_mainWindow.WindowHandle);
        if (_generalSettings.Current.StartMinimizedToTray && _tray.IsInstalled)
            _mainWindow.Hide();
        StartForegroundTracking();
    }

    private void OnIntervalChanged(int milliseconds)
    {
        try
        {
            _monitor.SetInterval(milliseconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            // The UI only offers valid values; ignore anything else.
        }
    }

    private void OnLoggingChanged(bool enabled)
    {
        if (enabled)
            _logger.Start();
        else
            _logger.Stop();
        _main.Settings.LogFilePath = _logger.CurrentPath;
    }

    private void OnFpsTargetChanged(string processName)
    {
        // While the foreground tracker drives the target, the manual text box is
        // display-only — never restart the trace from here.
        if (_syncingFpsTarget)
            return;

        try
        {
            _fps.Stop();
            _trackedFpsPid = 0;
            if (!string.IsNullOrWhiteSpace(processName))
                _fps.Start(processName);
        }
        catch (Exception ex)
        {
            _main.ShowBanner("FPS monitoring: " + ex.Message);
        }
    }

    private void OnFpsPeriodChanged(int periodMs)
    {
        try
        {
            _fps.SetPeriod(periodMs);
            // SetPeriod only affects the next Start; restart so the change is live.
            if (_fps.IsRunning && !string.IsNullOrEmpty(_fps.TargetName))
            {
                string target = _fps.TargetName;
                _fps.Stop();
                _fps.Start(target);
            }
        }
        catch (ArgumentOutOfRangeException)
        {
            // The UI only offers valid values; ignore anything else.
        }
    }

    /// <summary>Marshals a PresentMon callback-thread sample onto the UI thread.</summary>
    private void OnFpsSampleFromTraceThread(double fps)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => _main.ApplyFps(fps)));
    }

    // ---- Automatic foreground-window FPS tracking ----

    /// <summary>Starts the 1-second foreground poll timer.</summary>
    private void StartForegroundTracking()
    {
        _foregroundTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _foregroundTimer.Tick += (_, _) => PollForeground();
        _foregroundTimer.Start();
        _main.Settings.AutoTrackStatus = _main.Settings.AutoTrackForeground
            ? "Auto-tracking: following the foreground window"
            : "Auto-tracking off";
    }

    private void OnAutoTrackForegroundChanged(bool enabled)
    {
        if (_foregroundTimer == null)
            return;

        if (enabled)
        {
            _foregroundTimer.Start();
            _main.Settings.AutoTrackStatus = "Auto-tracking: following the foreground window";
        }
        else
        {
            _foregroundTimer.Stop();
            _trackedFpsPid = 0;
            _main.ResetFps();
            _main.Settings.AutoTrackStatus = "Auto-tracking off";
            // Re-apply the user's manual target when the user disables auto-tracking.
            _syncingFpsTarget = true;
            try
            {
                _fps.Stop();
                string? manual = _main.Settings.FpsTargetProcess;
                if (!string.IsNullOrWhiteSpace(manual))
                    _fps.Start(manual);
            }
            finally
            {
                _syncingFpsTarget = false;
            }
        }
    }

    /// <summary>One foreground poll: resolve the foreground window to a process name and retarget if needed.</summary>
    private void PollForeground()
    {
        if (!_main.Settings.AutoTrackForeground)
            return;

        try
        {
            IntPtr hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
                return;

            NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0)
                return;

            string name;
            try
            {
                using Process process = Process.GetProcessById((int)pid);
                name = process.ProcessName;
            }
            catch (ArgumentException)
            {
                // Process exited between the PID lookup and the name query — retry next tick.
                return;
            }

            if (FpsTrackingPolicy.IsIgnored(name))
                return;

            uint ownPid = (uint)Environment.ProcessId;
            if (!FpsTrackingPolicy.ShouldTrack(pid, ownPid, name))
                return;

            if (pid == _trackedFpsPid)
                return;

            RetargetFps(pid, name);
        }
        catch (Exception ex)
        {
            _main.Settings.AutoTrackStatus = "Auto-tracking error: " + ex.Message;
        }
    }

    /// <summary>Switches the PresentMon trace to a new process and resets FPS statistics.</summary>
    private void RetargetFps(uint pid, string processName)
    {
        try
        {
            _fps.Stop();
            _fps.Start(processName);
            _trackedFpsPid = pid;
            _main.ResetFps();

            // Mirror the tracked process into the settings text box (display-only while
            // auto-tracking is on; the guard suppresses the FpsTargetChanged restart).
            _syncingFpsTarget = true;
            try
            {
                _main.Settings.FpsTargetProcess = processName;
            }
            finally
            {
                _syncingFpsTarget = false;
            }

            _main.Settings.AutoTrackStatus = $"Auto-tracking: {processName} (PID {pid})";
        }
        catch (Exception ex)
        {
            _trackedFpsPid = 0;
            _main.Settings.AutoTrackStatus = "Auto-tracking error: " + ex.Message;
        }
    }

    private void OnOverlaySettingChanged(bool enabled)
    {
        if (!_syncingOverlaySetting)
            SetOverlayVisible(enabled);
    }

    /// <summary>Marshals a polling-thread snapshot onto the UI thread.</summary>
    private void OnSnapshotFromPollThread(MonitorSnapshot snapshot)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            _main.ApplySnapshot(snapshot);
            UpdateTrayTooltip(snapshot);
            if (_main.Settings.LoggingEnabled)
                _logger.Log(snapshot);
        }));
    }

    private void UpdateTrayTooltip(MonitorSnapshot snapshot)
    {
        double? cpuTemp = MaxValueOf(snapshot, s => s.HardwareType == HardwareType.Cpu && s.SensorType == SensorType.Temperature);
        double? gpuTemp = MaxValueOf(snapshot, s => s.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel
            && s.SensorType == SensorType.Temperature);

        string cpu = cpuTemp.HasValue ? cpuTemp.Value.ToString("F0", CultureInfo.InvariantCulture) + "°C" : "--";
        string gpu = gpuTemp.HasValue ? gpuTemp.Value.ToString("F0", CultureInfo.InvariantCulture) + "°C" : "--";
        _tray.UpdateTooltip($"CPU {cpu} | GPU {gpu}");
    }

    private static double? MaxValueOf(MonitorSnapshot snapshot, Func<SensorStats, bool> filter)
    {
        double? max = null;
        foreach (SensorStats sensor in snapshot.Sensors)
        {
            if (filter(sensor) && sensor.Current.HasValue && (!max.HasValue || sensor.Current.Value > max.Value))
                max = sensor.Current;
        }
        return max;
    }

    private void ToggleOverlay() => SetOverlayVisible(!(_overlay?.IsVisible ?? false));

    private void SetOverlayVisible(bool visible)
    {
        if (visible && _overlay == null)
        {
            _overlay = new OverlayWindow { DataContext = _overlayVm };
            _overlay.PositionInCorner(_main.Settings.OverlayCorner);
        }
        if (_overlay == null)
            return;

        if (visible)
            _overlay.Show();
        else
            _overlay.Hide();

        _syncingOverlaySetting = true;
        _main.Settings.OverlayEnabled = visible;
        _syncingOverlaySetting = false;
    }

    private void PositionOverlay(OverlayCorner corner)
    {
        if (_overlay is { IsVisible: true })
            _overlay.PositionInCorner(corner);
    }

    private void RestoreMainWindow()
    {
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    private void ShutdownApp()
    {
        _foregroundTimer?.Stop();
        _monitor.Stop();
        _monitor.Dispose();
        _fps.Dispose();
        _logger.Dispose();
        _tray.Dispose();
        _overlay?.Close();
        _mainWindow.RequestExit();
        Shutdown();
    }
}