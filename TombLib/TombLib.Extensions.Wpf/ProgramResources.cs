using System.Diagnostics.CodeAnalysis;
using System.Windows;
using System.Windows.Media;

namespace TombLib.Extensions.Wpf;

/// <summary>
/// The keys of the colors and distances of the program, for <c>DynamicResource</c> in XAML and <see cref="FrameworkElement.SetResourceReference"/> in code. What uses them looks right in each theme and follows a change
/// of it. The controls of WPF have the look of the program without them.
/// </summary>
/// <remarks>These are all the resources that extensions can rely on. The other keys of the program change without notice.</remarks>
/// <example>
/// <code>
/// &lt;Border Background="{DynamicResource {x:Static e:ProgramResources.Background}}" /&gt;
/// </code>
/// </example>
[Experimental(ExperimentalTypes.Panels)]
public static class ProgramResources
{
    // Properties and no constants: the compiler would write a constant into the extension, which would then keep an old key.

    /// <summary>Gets the key of the ground of panels and windows, a <see cref="Brush"/>.</summary>
    public static object Background { get; } = "Brush_Background";

    /// <summary>Gets the key of the ground of something that stands out from it, a <see cref="Brush"/>.</summary>
    public static object RaisedBackground { get; } = "Brush_Background_High";

    /// <summary>Gets the key of the ground of something that lies deeper, such as a list, a <see cref="Brush"/>.</summary>
    public static object SunkenBackground { get; } = "Brush_Background_Low";

    /// <summary>Gets the key of the lines around and between things, a <see cref="Brush"/>.</summary>
    public static object Border { get; } = "Brush_Border";

    /// <summary>Gets the key of the text, a <see cref="Brush"/>.</summary>
    public static object Text { get; } = "Brush_Text";

    /// <summary>Gets the key of a text that matters less, a <see cref="Brush"/>.</summary>
    public static object MutedText { get; } = "Brush_Text_Muted";

    /// <summary>Gets the key of a warning, a <see cref="Brush"/>.</summary>
    public static object WarningText { get; } = "Brush_Text_Warning";

    /// <summary>Gets the key of an error, a <see cref="Brush"/>.</summary>
    public static object ErrorText { get; } = "Brush_Text_Error";

    /// <summary>Gets the key of the ground of what is selected, a <see cref="Brush"/>.</summary>
    public static object Selection { get; } = "Brush_Selection";

    /// <summary>Gets the key of the text on <see cref="Selection"/>, a <see cref="Brush"/>.</summary>
    public static object SelectedText { get; } = "Brush_Text_OnHighlight";

    /// <summary>Gets the key of the small distance between things that belong together, a <see cref="Thickness"/>.</summary>
    public static object SmallSpace { get; } = "Metric_SmallThickness";

    /// <summary>Gets the key of the usual distance to an edge, a <see cref="Thickness"/>.</summary>
    public static object MediumSpace { get; } = "Metric_MediumThickness";

    /// <summary>Gets the key of the distance between groups, a <see cref="Thickness"/>.</summary>
    public static object LargeSpace { get; } = "Metric_LargeThickness";

    /// <summary>Gets the key of the size of a heading, a <see cref="double"/>.</summary>
    public static object TitleFontSize { get; } = "Metric_LargeFontSize";
}
