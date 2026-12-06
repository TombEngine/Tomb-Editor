using System;
using System.Windows.Controls;
using DarkUI.WPF;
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

        _ = ThemeTokens.WhenChanged(this, () => Source = IconSources.Load(_id));
    }
}
