using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace DarkUI.WPF.Converters;

/// <summary>
/// Shows an element for a text that is not empty, and collapses it for an empty one.
/// </summary>
public sealed class TextToVisibilityConverter : IValueConverter
{
	/// <inheritdoc/>
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is string { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}
