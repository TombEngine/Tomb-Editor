using System.Windows;
using System.Windows.Controls;
using Nickelony.CodeKit.Markdown;
using Nickelony.CodeKit.Markdown.Wpf;

namespace TombLib.Workbench.Wpf.Controls;

/// <summary>
/// Shows Markdown text as formatted content: the text of the "About this engine" panel (from the manifest of an engine package) and, later, the description of a plugin. The content is
/// made with the Markdown renderer of the Nickelony CodeKit, in the theme that <see cref="Theming.NickelonyThemeBridge"/> maps from the DarkUI palette, and it follows the size of the
/// control: the width is not limited to the tooltip width of the default theme, and the content scrolls when it is taller than the control.
/// </summary>
public sealed class MarkdownView : Decorator
{
    /// <summary>Identifies the <see cref="Markdown"/> dependency property.</summary>
    public static readonly DependencyProperty MarkdownProperty = DependencyProperty.Register(
        nameof(Markdown),
        typeof(string),
        typeof(MarkdownView),
        new PropertyMetadata(string.Empty, OnMarkdownChanged));

    private static readonly MarkdownRenderTheme s_theme = MarkdownRenderTheme.Default with
    {
        MaxWidth = double.PositiveInfinity,
        MaxHeight = double.PositiveInfinity,
        BodyFontSize = 11.0
    };

    private static readonly MarkdownRenderOptions s_options = MarkdownRenderOptions.Default with
    {
        AllowContentInteraction = true
    };

    /// <summary>Gets or sets the Markdown text to show.</summary>
    public string Markdown
    {
        get => (string)GetValue(MarkdownProperty);
        set => SetValue(MarkdownProperty, value);
    }

    private static void OnMarkdownChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var view = (MarkdownView)sender;
        string text = e.NewValue as string ?? string.Empty;

        view.Child = text.Length == 0 ? null : MarkdownRenderer.CreateContent(text, s_theme, s_options);
    }
}
