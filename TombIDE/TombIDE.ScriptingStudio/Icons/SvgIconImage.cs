using DarkUI.WPF;
using DarkUI.WPF.Theming;
using System;
using System.Windows;
using System.Windows.Controls;
using TombLib.Icons;

namespace TombIDE.ScriptingStudio.Icons;

/// <summary>
/// An SVG icon of <c>TombLib.Icons</c> in a view, named in XAML by its path (<c>General/copy</c>): it takes the small icon style of DarkUI and is loaded again when the palette
/// changes, because a light palette inverts the glyph colours.
/// </summary>
/// <remarks>
/// The control follows <see cref="ThemeManager.ThemeDefinitionChanged"/> only while it is in a window, so a view that goes away does not stay alive through the static event.
/// </remarks>
internal sealed class SvgIconImage : Image
{
	private static readonly NLog.Logger s_logger = NLog.LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Identifies the <see cref="Icon"/> property.
	/// </summary>
	public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
		nameof(Icon),
		typeof(string),
		typeof(SvgIconImage),
		new PropertyMetadata(null, static (d, _) => ((SvgIconImage)d).Refresh()));

	/// <summary>
	/// Initializes a new instance of the <see cref="SvgIconImage"/> class.
	/// </summary>
	public SvgIconImage()
	{
		SetResourceReference(StyleProperty, "SmallImageIcon");

		Loaded += HandleLoaded;
		Unloaded += HandleUnloaded;
	}

	/// <summary>
	/// Gets or sets the path of the icon (category and name, such as <c>General/copy</c>), or <see langword="null"/> for none.
	/// </summary>
	public string? Icon
	{
		get => (string?)GetValue(IconProperty);
		set => SetValue(IconProperty, value);
	}

	private void Refresh()
	{
		if (string.IsNullOrEmpty(Icon))
		{
			Source = null;

			return;
		}

		try
		{
			Source = IconSources.Load(IconId.Parse(Icon));
		}
		catch (Exception exception) when (exception is ArgumentException or System.IO.FileNotFoundException)
		{
			// A view with no icon still works, and the name that no icon has is in the log.
			s_logger.Warn(exception, "The icon '{Icon}' could not be loaded.", Icon);

			Source = null;
		}
	}

	private void HandleLoaded(object sender, RoutedEventArgs e)
	{
		ThemeManager.ThemeDefinitionChanged -= HandleThemeChanged;
		ThemeManager.ThemeDefinitionChanged += HandleThemeChanged;

		// The palette may have changed while the icon was not in a window.
		Refresh();
	}

	private void HandleUnloaded(object sender, RoutedEventArgs e)
		=> ThemeManager.ThemeDefinitionChanged -= HandleThemeChanged;

	private void HandleThemeChanged(ThemeDefinition theme)
		=> Dispatcher.BeginInvoke(Refresh);
}
