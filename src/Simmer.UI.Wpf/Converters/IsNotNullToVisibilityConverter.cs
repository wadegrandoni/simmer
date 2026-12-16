using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Simmer.UI.Wpf.Converters;

/// <summary>
/// Converts a nullable value to Visibility.
/// Not null = Visible, Null = Collapsed.
/// </summary>
public class IsNotNullToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value != null ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
