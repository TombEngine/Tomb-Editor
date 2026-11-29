using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace TombIDE.Wpf.Converters;

/// <summary>
/// Turns a size in pixels into the height or the width of a row or a column and back, so that a splitter that sets the size of a row writes it to the view model that keeps it (the height of the
/// Output pane of the Level Manager).
/// </summary>
public sealed class DoubleToGridLengthConverter : IValueConverter
{
	/// <inheritdoc/>
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is double pixels ? new GridLength(pixels) : GridLength.Auto;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is GridLength { IsAbsolute: true } length ? length.Value : Binding.DoNothing;
}
