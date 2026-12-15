using System;
using System.Globalization;
using System.Windows.Data;

namespace TombIDE.Wpf.Converters;

/// <summary>
/// Gives a share of a length, less an offset and at most a maximum: the banner of a plugin is at most this share of the details pane, so that a tall image leaves room for the description, and the
/// project switcher of the title bar is at most half of the bar less the room that the Command Center and its buttons need. A length that is not laid out yet gives the maximum (no limit by default).
/// </summary>
public sealed class FractionConverter : IValueConverter
{
	/// <summary>Gets or sets the share of the length, from 0 to 1.</summary>
	public double Fraction { get; set; } = 0.5;

	/// <summary>Gets or sets the length that is taken off the share; 0 by default. The result is never below 0.</summary>
	public double Offset { get; set; }

	/// <summary>Gets or sets the largest result; unlimited by default.</summary>
	public double Maximum { get; set; } = double.PositiveInfinity;

	/// <inheritdoc/>
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is double length && length > 0.0 ? Math.Min(Maximum, Math.Max(0.0, (length * Fraction) - Offset)) : Maximum;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}
