using DarkUI.WPF.CustomControls;
using System;
using System.Globalization;
using System.Windows.Data;
using TombIDE.Presentation.Shell.Notices;

namespace TombIDE.Wpf.Converters;

/// <summary>
/// Maps the severity of a notice of the view models to the severity of the <see cref="InfoBar"/> of DarkUI, which knows no application type.
/// </summary>
public sealed class SeverityToInfoBarConverter : IValueConverter
{
	/// <inheritdoc/>
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
	{
		NoticeSeverity.Warning => InfoBarSeverity.Warning,
		NoticeSeverity.Error => InfoBarSeverity.Error,
		_ => InfoBarSeverity.Information
	};

	/// <inheritdoc/>
	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
		=> throw new NotSupportedException();
}
