#nullable enable

using System;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;

namespace TombLib.Icons;

/// <summary>
/// Provides vector icons to XAML from relative paths such as Actions/Transport/Start.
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
    /// <returns>
    /// A binding (or its expression, as a binding markup gives it) to the image where the value is for a dependency property or a setter: a template or a style seals its values and freezes a <see cref="System.Windows.Freezable"/> that it holds
    /// as a literal, and a frozen image cannot take the drawing of another theme, while the value of a binding is not held by it. The image itself for any other target.
    /// </returns>
    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var image = IconSources.LoadLive(Path);

        return serviceProvider.GetService(typeof(IProvideValueTarget)) is IProvideValueTarget { TargetObject: Setter } or IProvideValueTarget { TargetProperty: DependencyProperty }
            ? new Binding { Source = image, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider)
            : image;
    }
}
