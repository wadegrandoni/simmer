using System;
using System.Globalization;
using System.Windows.Data;

namespace Simmer.UI.Wpf.Converters;

/// <summary>
/// Returns true if the value is not null, false otherwise.
/// </summary>
public class IsNotNullConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value != null;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
