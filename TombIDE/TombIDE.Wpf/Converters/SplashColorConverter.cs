using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using TombIDE.Core.Game;

namespace TombIDE.Wpf.Converters;

/// <summary>
/// Converts the colour of the splash screen of the view models (red, green and blue, with no WPF type) to the colour of a colour button and back.
/// </summary>
public sealed class SplashColorConverter : IValueConverter
{
	/// <inheritdoc/>
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is SplashColor color ? Color.FromRgb(color.Red, color.Green, color.Blue) : Colors.White;

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> value is Color color ? new SplashColor(color.R, color.G, color.B) : SplashColor.White;
}
