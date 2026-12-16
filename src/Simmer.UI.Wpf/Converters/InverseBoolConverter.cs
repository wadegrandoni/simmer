using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Simmer.UI.Wpf.Converters;

/// <summary>
/// Inverts a boolean value.
/// True becomes False, False becomes True. For a Visibility property, True is Collapsed and False is Visible.
/// </summary>
public class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (targetType == typeof(Visibility))
        {
            return value is true ? Visibility.Collapsed : Visibility.Visible;
        }
        if (value is bool boolValue)
        {
            return !boolValue;
        }
        return false;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool boolValue)
        {
            return !boolValue;
        }
        return false;
    }
}
