using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using RigVitals.Services;

namespace RigVitals.Converters;

/// <summary>
/// Converts a "#RRGGBB" theme-slot string into a brush for swatch previews.
/// Invalid or missing values render transparent so bad input never crashes the UI.
/// </summary>
public sealed class HexColorToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        ThemeService.TryParseColor(value as string, out Color color) ? new SolidColorBrush(color) : Brushes.Transparent;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}