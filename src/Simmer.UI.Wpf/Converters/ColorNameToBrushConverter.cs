using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace Simmer.UI.Wpf.Converters;

public class ColorNameToBrushConverter : IValueConverter
{
    public static ColorNameToBrushConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var colorName = value?.ToString()?.ToLowerInvariant();
        return colorName switch
        {
            "green" => Brushes.Green,
            "red" => Brushes.Red,
            "orange" => Brushes.Orange,
            "gray" or "grey" => Brushes.Gray,
            _ => Brushes.Gray
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
