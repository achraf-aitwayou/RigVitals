using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using RigVitals.Models;

namespace RigVitals.Converters;

/// <summary>
/// Maps a <see cref="ThermalLevel"/> to a translucent pill background brush.
/// Unknown levels render in a subtle translucent gray.
/// </summary>
public sealed class ThermalLevelToPillBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var level = value is ThermalLevel thermal ? thermal : ThermalLevel.Unknown;
        string key = level switch
        {
            ThermalLevel.Normal => "NormalBrush",
            ThermalLevel.Warm => "WarmBrush",
            ThermalLevel.Hot => "HotBrush",
            ThermalLevel.Critical => "CriticalBrush",
            _ => "SubtleTextBrush",
        };
        if (Application.Current?.Resources[key] is SolidColorBrush baseBrush)
        {
            var color = baseBrush.Color;
            return new SolidColorBrush(Color.FromArgb(0x33, color.R, color.G, color.B));
        }
        return new SolidColorBrush(Color.FromArgb(0x33, 0x9C, 0xA3, 0xAF));
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
