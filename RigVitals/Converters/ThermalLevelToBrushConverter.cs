using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using RigVitals.Models;

namespace RigVitals.Converters;

/// <summary>
/// Maps a <see cref="ThermalLevel"/> to the theme brush used for color coding.
/// Unknown levels render in the subtle text color.
/// </summary>
public sealed class ThermalLevelToBrushConverter : IValueConverter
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
        return Application.Current?.Resources[key] is Brush brush ? brush : Brushes.Gray;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}