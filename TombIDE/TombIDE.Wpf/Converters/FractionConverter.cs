using System;
using System.Globalization;
using System.Windows.Data;

namespace TombIDE.Wpf.Converters;

/// <summary>
/// Gives a share of a length: the banner of a plugin is at most this share of the details pane, so that a tall image leaves room for the description. A length that is not laid out yet gives no
/// limit.
/// </summary>
public sealed class FractionConverter : IValueConverter
{
	/// <summary>Gets or sets the share of the length, from 0 to 1.</summary>
	public double Fraction { get; set; } = 0.5;

	/// <inheritdoc/>
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is double length && length > 0.0 ? length * Fraction : double.PositiveInfinity;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}
