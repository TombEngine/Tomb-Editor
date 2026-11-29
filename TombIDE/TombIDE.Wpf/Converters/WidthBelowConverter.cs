using System;
using System.Globalization;
using System.Windows.Data;

namespace TombIDE.Wpf.Converters;

/// <summary>
/// Gives one value for a width below a threshold and another for a wider one, for a view that shows shorter labels when its pane is narrow: the toolbar band of the plugin list needs about 430 px
/// for its full labels (design R10). A width that is not laid out yet counts as wide.
/// </summary>
public sealed class WidthBelowConverter : IValueConverter
{
	/// <summary>Gets or sets the width below which the value is <see cref="Below"/>.</summary>
	public double Threshold { get; set; }

	/// <summary>Gets or sets the value for a width below the threshold; <see langword="true"/> by default.</summary>
	public object Below { get; set; } = true;

	/// <summary>Gets or sets the value for a width at the threshold or above; <see langword="false"/> by default.</summary>
	public object NotBelow { get; set; } = false;

	/// <inheritdoc/>
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is double width && width > 0.0 && width < Threshold ? Below : NotBelow;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}
