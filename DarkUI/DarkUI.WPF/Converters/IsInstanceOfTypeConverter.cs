using System;
using System.Globalization;
using System.Windows.Data;

namespace DarkUI.WPF.Converters;

/// <summary>Tells whether a value is an instance of the type in the parameter.</summary>
public class IsInstanceOfTypeConverter : IValueConverter
{
	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
		=> parameter is Type type && type.IsInstanceOfType(value);

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}
