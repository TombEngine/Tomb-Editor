using DarkUI.WPF;
using DarkUI.WPF.Theming;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombLib.Icons;

namespace TombIDE.ScriptingStudio.Icons;

/// <summary>
/// The icon of a file in a view, the one of the File Explorer for its extension, loaded again when the palette changes.
/// </summary>
/// <remarks>
/// The group headers of Problems, Find in Files and References show it, so a file looks the same in every list.
/// </remarks>
internal sealed class FileIconImage : Image
{
	/// <summary>
	/// Identifies the <see cref="FilePath"/> property.
	/// </summary>
	public static readonly DependencyProperty FilePathProperty = DependencyProperty.Register(
		nameof(FilePath),
		typeof(string),
		typeof(FileIconImage),
		new PropertyMetadata(null, static (d, _) => ((FileIconImage)d).Refresh()));

	/// <summary>
	/// Initializes a new instance of the <see cref="FileIconImage"/> class.
	/// </summary>
	public FileIconImage()
	{
		SetResourceReference(StyleProperty, "SmallImageIcon");

		Loaded += HandleLoaded;
		Unloaded += HandleUnloaded;
	}

	/// <summary>
	/// Gets or sets the path (or the name) of the file.
	/// </summary>
	public string? FilePath
	{
		get => (string?)GetValue(FilePathProperty);
		set => SetValue(FilePathProperty, value);
	}

	private void Refresh()
		=> Source = FilePath is { Length: > 0 } path ? IconSources.Load(ExplorerIcons.Pick("file", path)) : null;

	private void HandleLoaded(object sender, RoutedEventArgs e)
	{
		ThemeManager.ThemeDefinitionChanged -= HandleThemeChanged;
		ThemeManager.ThemeDefinitionChanged += HandleThemeChanged;

		Refresh();
	}

	private void HandleUnloaded(object sender, RoutedEventArgs e)
		=> ThemeManager.ThemeDefinitionChanged -= HandleThemeChanged;

	private void HandleThemeChanged(ThemeDefinition theme)
		=> Dispatcher.BeginInvoke(Refresh);
}
