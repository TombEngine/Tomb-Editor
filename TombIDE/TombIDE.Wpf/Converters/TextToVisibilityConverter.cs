using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace TombIDE.Wpf.Converters;

/// <summary>
/// Shows an element for a text that is not empty, and collapses it for an empty one (the chips of a row exist only when the row has the text for them).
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
