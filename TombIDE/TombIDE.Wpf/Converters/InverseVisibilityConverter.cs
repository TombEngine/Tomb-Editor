using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace TombIDE.Wpf.Converters;

/// <summary>
/// Shows an element while a value is <see langword="false"/> and collapses it while it is <see langword="true"/>: the empty state of a picture next to the picture.
/// </summary>
public sealed class InverseVisibilityConverter : IValueConverter
{
	/// <inheritdoc/>
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is true ? Visibility.Collapsed : Visibility.Visible;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}
