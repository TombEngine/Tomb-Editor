using DarkUI.WPF;
using System.Windows;
using System.Windows.Controls;
using TombIDE.Wpf.Imaging;

namespace TombIDE.Wpf.Controls;

/// <summary>
/// An icon of <c>TombLib.Icons</c> that a view names by its key (<c>General/plus_math</c>) and that loads again when the theme changes, because a light palette inverts the glyph colors.
/// Unlike <see cref="Image"/> with the <c>IconImage</c> converter it has no fixed size: the view sets the width and the height, so that the vector is drawn at that size (the 32 px tiles).
/// </summary>
/// <remarks>
/// The icon follows the theme only while it is in a window (<see cref="ThemeTokens.WhenChanged"/>), so a view that goes away does not stay alive through the static event.
/// </remarks>
public sealed class ShellIconImage : Image
{
	/// <summary>Identifies the <see cref="IconKey"/> dependency property.</summary>
	public static readonly DependencyProperty IconKeyProperty = DependencyProperty.Register(
		nameof(IconKey), typeof(string), typeof(ShellIconImage), new PropertyMetadata(null, static (d, _) => ((ShellIconImage)d).Refresh()));

	/// <summary>
	/// Initializes a new instance of the <see cref="ShellIconImage"/> class.
	/// </summary>
	public ShellIconImage()
		=> _ = ThemeTokens.WhenChanged(this, Refresh, deferred: true);

	/// <summary>Gets or sets the key of the icon (category and name, such as <c>General/plus_math</c>), or <see langword="null"/> for none.</summary>
	public string? IconKey
	{
		get => (string?)GetValue(IconKeyProperty);
		set => SetValue(IconKeyProperty, value);
	}

	private void Refresh()
		=> Source = string.IsNullOrEmpty(IconKey) ? null : ShellImageConverter.Load(ShellImageKind.Icon, IconKey);
}
