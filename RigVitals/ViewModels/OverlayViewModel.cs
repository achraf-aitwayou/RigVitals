using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using LibreHardwareMonitor.Hardware;
using RigVitals.Models;
using RigVitals.Services;
using System.Windows.Media;

namespace RigVitals.ViewModels;

/// <summary>Compact readout for the borderless overlay HUD.</summary>
public sealed partial class OverlayViewModel : ObservableObject
{
    [ObservableProperty]
    private string _cpuTemp = "--";

    [ObservableProperty]
    private string _gpuTemp = "--";

    [ObservableProperty]
    private string _cpuLoad = "--";

    [ObservableProperty]
    private string _gpuLoad = "--";

    [ObservableProperty]
    private string _memory = "--";

    [ObservableProperty]
    private string _fps = "--";

    [ObservableProperty]
    private string _fpsLow1 = "--";

    [ObservableProperty]
    private string _frameMs = "--";

    // --- Overlay styling (driven by OverlaySettingsService.Current) ---

    [ObservableProperty]
    private Brush _cardBackgroundBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _labelBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _valueBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _fpsBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _hotBrush = Brushes.Transparent;

    [ObservableProperty]
    private double _cardBorderThickness;

    [ObservableProperty]
    private int _textScale = 14;

    [ObservableProperty]
    private bool _textShadowEnabled = true;

    [ObservableProperty]
    private bool _showFooterHint;

    /// <summary>Value font size follows the configured scale.</summary>
    public int ValueFontSize => TextScale;

    public int LabelFontSize => Math.Max(8, TextScale - 2);

    public int FooterFontSize => Math.Max(7, TextScale - 5);

    public int HeaderFontSize => Math.Max(8, TextScale - 4);

    partial void OnTextScaleChanged(int value)
    {
        OnPropertyChanged(nameof(ValueFontSize));
        OnPropertyChanged(nameof(LabelFontSize));
        OnPropertyChanged(nameof(FooterFontSize));
        OnPropertyChanged(nameof(HeaderFontSize));
    }

    /// <summary>Projects the active overlay styling onto the observable surface.</summary>
    public void ApplyOverlaySettings(OverlaySettings settings)
    {
        LabelBrush = BuildBrush(settings.LabelColor, LabelBrush);
        ValueBrush = BuildBrush(settings.ValueColor, ValueBrush);
        FpsBrush = BuildBrush(settings.FpsColor, FpsBrush);
        HotBrush = BuildBrush(settings.HotColor, HotBrush);
        CardBackgroundBrush = BuildBrushWithAlpha(settings.CardTint, settings.BackgroundOpacity);
        CardBorderThickness = settings.BackgroundOpacity > 0 ? 1 : 0;
        TextScale = settings.TextScale;
        TextShadowEnabled = settings.TextShadow;
        ShowFooterHint = settings.ShowFooterHint;
    }

    private static Brush BuildBrush(string hex, Brush fallback) =>
        ThemeService.TryParseColor(hex, out Color color) ? new SolidColorBrush(color) : fallback;

    private static Brush BuildBrushWithAlpha(string hex, int opacityPercent)
    {
        if (!ThemeService.TryParseColor(hex, out Color color))
            return Brushes.Transparent;

        byte alpha = (byte)Math.Clamp(Math.Round(opacityPercent * 255.0 / 100.0), 0, 255);
        return new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
    }

    /// <summary>Called on the UI thread for every FPS sample.</summary>
    public void Apply(FpsMetrics fps)
    {
        Fps = fps.DisplayFps;
        FpsLow1 = fps.DisplayLow1;
        FrameMs = fps.DisplayFrameMs;
    }

    public void Apply(MonitorSnapshot snapshot)
    {
        CpuTemp = FormatTemp(MaxOf(snapshot, s => s.HardwareType == HardwareType.Cpu && s.SensorType == SensorType.Temperature));
        GpuTemp = FormatTemp(MaxOf(snapshot, s => s.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel
            && s.SensorType == SensorType.Temperature));
        CpuLoad = FormatPercent(MaxOf(snapshot, s => s.HardwareType == HardwareType.Cpu && s.SensorType == SensorType.Load));
        GpuLoad = FormatPercent(MaxOf(snapshot, s => s.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel
            && s.SensorType == SensorType.Load));

        if (snapshot.MemoryTotalBytes is > 0 && snapshot.MemoryUsedBytes.HasValue)
        {
            Memory = string.Format(
                CultureInfo.InvariantCulture,
                "{0:F1} / {1:F1} GB",
                snapshot.MemoryUsedBytes.Value / 1024.0 / 1024.0 / 1024.0,
                snapshot.MemoryTotalBytes.Value / 1024.0 / 1024.0 / 1024.0);
        }
        else
        {
            Memory = "--";
        }
    }

    private static double? MaxOf(MonitorSnapshot snapshot, Func<SensorStats, bool> filter)
    {
        double? max = null;
        foreach (SensorStats sensor in snapshot.Sensors)
        {
            if (filter(sensor) && sensor.Current.HasValue && (!max.HasValue || sensor.Current.Value > max.Value))
                max = sensor.Current;
        }
        return max;
    }

    private static string FormatTemp(double? value) =>
        value.HasValue ? value.Value.ToString("F0", CultureInfo.InvariantCulture) + "°C" : "--";

    private static string FormatPercent(double? value) =>
        value.HasValue ? value.Value.ToString("F0", CultureInfo.InvariantCulture) + "%" : "--";
}