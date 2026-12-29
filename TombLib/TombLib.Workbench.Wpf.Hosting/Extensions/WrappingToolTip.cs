using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Makes tooltips for texts of extensions, which can be long, such as the reason of an error with a path in it. A tooltip with a plain text is one line that ends at the edge of the screen.
/// </summary>
internal static class WrappingToolTip
{
    private const double LongestLine = 500.0;

    private static readonly DataTemplate s_template = CreateTemplate();

    /// <summary>
    /// Makes an empty tooltip, whose content is a text.
    /// </summary>
    /// <returns>The tooltip.</returns>
    public static ToolTip Create()
        => new() { ContentTemplate = s_template };

    private static DataTemplate CreateTemplate()
    {
        var text = new FrameworkElementFactory(typeof(TextBlock));

        text.SetBinding(TextBlock.TextProperty, new Binding());
        text.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        text.SetValue(FrameworkElement.MaxWidthProperty, LongestLine);

        var template = new DataTemplate { VisualTree = text };
        template.Seal();

        return template;
    }
}
