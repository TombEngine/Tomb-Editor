using DarkUI.WPF;
using DarkUI.WPF.Theming;
using System.Windows;
using System.Windows.Controls;

namespace TombIDE.ScriptingStudio.Icons;

/// <summary>
/// A <see cref="StudioIcon"/> in a view: an image that is drawn again when the palette changes.
/// </summary>
/// <remarks>
/// The control follows <see cref="ThemeManager.ThemeDefinitionChanged"/> only while it is in a window, so a view that goes away does not stay alive through
/// the static event.
/// </remarks>
internal sealed class StudioIconImage : Image
{
	/// <summary>
	/// Identifies the <see cref="Icon"/> property.
	/// </summary>
	public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
		nameof(Icon),
		typeof(StudioIcon?),
		typeof(StudioIconImage),
		new PropertyMetadata(null, static (d, _) => ((StudioIconImage)d).Refresh()));

	/// <summary>
	/// Initializes a new instance of the <see cref="StudioIconImage"/> class.
	/// </summary>
	public StudioIconImage()
	{
		Width = 14.0;
		Height = 14.0;
		SnapsToDevicePixels = true;
		UseLayoutRounding = true;

		Loaded += HandleLoaded;
		Unloaded += HandleUnloaded;
	}

	/// <summary>
	/// Gets or sets the icon, or <see langword="null"/> for none.
	/// </summary>
	public StudioIcon? Icon
	{
		get => (StudioIcon?)GetValue(IconProperty);
		set => SetValue(IconProperty, value);
	}

	private void Refresh()
		=> Source = Icon is { } icon ? StudioIcons.Get(icon) : null;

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
