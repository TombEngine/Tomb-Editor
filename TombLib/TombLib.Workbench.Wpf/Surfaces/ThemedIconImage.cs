using System;
using System.Windows;
using System.Windows.Controls;
using DarkUI.WPF;
using DarkUI.WPF.Theming;
using TombLib.Icons;

namespace TombLib.Workbench.Wpf.Surfaces;

/// <summary>
/// An icon of <c>TombLib.Icons</c> that reloads itself when the theme changes, because light palettes need the glyph colours inverted.
/// </summary>
/// <remarks>
/// The icon follows <see cref="ThemeManager.ThemeDefinitionChanged"/> only while it is in a window, so a closed menu does not stay alive through
/// the static event. It takes the <c>SmallImageIcon</c> style of DarkUI, which bounds the icon to 16 by 16 units and reads the icon opacity of the palette.
/// </remarks>
internal sealed class ThemedIconImage : Image
{
    private readonly IconId _id;

    /// <summary>
    /// Initializes a new instance of the <see cref="ThemedIconImage"/> class.
    /// </summary>
    /// <param name="id">The icon.</param>
    /// <exception cref="System.IO.FileNotFoundException">The icon does not exist.</exception>
    internal ThemedIconImage(IconId id)
    {
        _id = id;

        Source = IconSources.Load(id);

        SetResourceReference(StyleProperty, "SmallImageIcon");

        Loaded += HandleLoaded;
        Unloaded += HandleUnloaded;
    }

    private void HandleLoaded(object sender, RoutedEventArgs e)
    {
        ThemeManager.ThemeDefinitionChanged -= HandleThemeChanged;
        ThemeManager.ThemeDefinitionChanged += HandleThemeChanged;

        // The theme may have changed while the icon was not in a window.
        Source = IconSources.Load(_id);
    }

    private void HandleUnloaded(object sender, RoutedEventArgs e)
        => ThemeManager.ThemeDefinitionChanged -= HandleThemeChanged;

    private void HandleThemeChanged(ThemeDefinition theme)
        => Source = IconSources.Load(_id);
}
