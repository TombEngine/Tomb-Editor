using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace TombIDE.Wpf.Converters;

/// <summary>
/// Turns a flag into the height or the width of a row or a column: the banner row of the plugin details is a share of the pane when the plugin has a banner and no row at all when it has none.
/// </summary>
public sealed class BoolToGridLengthConverter : IValueConverter
{
	/// <summary>Gets or sets the length for <see langword="true"/>.</summary>
	public GridLength TrueValue { get; set; } = new(1.0, GridUnitType.Star);

	/// <summary>Gets or sets the length for <see langword="false"/>.</summary>
	public GridLength FalseValue { get; set; } = new(0.0);

	/// <inheritdoc/>
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is true ? TrueValue : FalseValue;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}
