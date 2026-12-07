#nullable enable

using System;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;

namespace TombLib.Icons;

/// <summary>
/// Provides vector icons to XAML from relative paths such as Actions/Playback/Play.
/// </summary>
public sealed class IconExtension : MarkupExtension
{
    /// <summary>
    /// Gets or sets the category/name path of the icon.
    /// </summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>
    /// Creates an icon extension whose path can be assigned in XAML.
    /// </summary>
    public IconExtension()
    {
    }

    /// <summary>
    /// Creates an icon extension for the specified relative path.
    /// </summary>
    public IconExtension(string path)
    {
        Path = path;
    }

    /// <summary>
    /// Gives the image of the icon, which follows the theme (<see cref="IconSources.LoadLive(string)"/>).
    /// </summary>
    /// <param name="serviceProvider">The services of the XAML reader.</param>
    /// <returns>The image, or a binding to it where the value is the value of a setter of a style or of a template, which freezes an image that it holds.</returns>
    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var image = IconSources.LoadLive(Path);

        return serviceProvider.GetService(typeof(IProvideValueTarget)) is IProvideValueTarget { TargetObject: Setter }
            ? new Binding { Source = image, Mode = BindingMode.OneWay }
            : image;
    }
}
