using System;
using System.Globalization;
using System.Windows.Data;

namespace DarkUI.WPF.Converters;

/// <summary>
/// Turns a flag into one of two numbers, such as the opacity of an element that is off and of one that is on.
/// </summary>
public sealed class BoolToDoubleConverter : IValueConverter
{
	/// <summary>Gets or sets the number for <see langword="true"/>.</summary>
	public double TrueValue { get; set; } = 1.0;

	/// <summary>Gets or sets the number for <see langword="false"/>.</summary>
	public double FalseValue { get; set; }

	/// <inheritdoc/>
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is true ? TrueValue : FalseValue;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}
