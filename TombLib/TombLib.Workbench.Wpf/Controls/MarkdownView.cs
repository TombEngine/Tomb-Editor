using Nickelony.CodeKit.Markdown;
using Nickelony.CodeKit.Markdown.Wpf;
using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TombLib.Utils;

namespace TombLib.Workbench.Wpf.Controls;

/// <summary>
/// Shows Markdown text as formatted content: the text of the "About this engine" panel (from the manifest of an engine package) and the description of a plugin. The content is
/// made with the Markdown renderer of the Nickelony CodeKit, in the theme that <see cref="Theming.NickelonyThemeBridge"/> maps from the DarkUI palette, and it follows the size of the
/// control: the width is not limited to the tooltip width of the default theme, and the content scrolls when it is taller than the control. A link opens in the browser of the user
/// through the shell (<see cref="ShellLauncher"/>).
/// </summary>
public sealed class MarkdownView : Decorator
{
    /// <summary>Identifies the <see cref="Markdown"/> dependency property.</summary>
    public static readonly DependencyProperty MarkdownProperty = DependencyProperty.Register(
        nameof(Markdown),
        typeof(string),
        typeof(MarkdownView),
        new PropertyMetadata(string.Empty, OnMarkdownChanged));

    /// <summary>The size of the body text in device-independent pixels when none is set: the size of the text of the interface.</summary>
    public const double DefaultBodyFontSize = 11.0;

    private static readonly MarkdownRenderTheme s_theme = MarkdownRenderTheme.Default with
    {
        MaxWidth = double.PositiveInfinity,
        MaxHeight = double.PositiveInfinity,
        BodyFontSize = DefaultBodyFontSize
    };

    private static readonly MarkdownRenderOptions s_options = MarkdownRenderOptions.Default with
    {
        AllowContentInteraction = true,
        OpenHyperlink = OpenInBrowser
    };

    /// <summary>Identifies the <see cref="IsPlainText"/> dependency property.</summary>
    public static readonly DependencyProperty IsPlainTextProperty = DependencyProperty.Register(
        nameof(IsPlainText),
        typeof(bool),
        typeof(MarkdownView),
        new PropertyMetadata(false, OnMarkdownChanged));

    /// <summary>Identifies the <see cref="BodyFontSize"/> dependency property.</summary>
    public static readonly DependencyProperty BodyFontSizeProperty = DependencyProperty.Register(
        nameof(BodyFontSize),
        typeof(double),
        typeof(MarkdownView),
        new PropertyMetadata(DefaultBodyFontSize, OnMarkdownChanged),
        static value => value is double size && double.IsFinite(size) && size > 0.0 && size <= MarkdownRenderTheme.MaxFontSize);

    /// <summary>Gets or sets the Markdown text to show.</summary>
    public string Markdown
    {
        get => (string)GetValue(MarkdownProperty);
        set => SetValue(MarkdownProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the text is shown as it is, with its own line breaks and no Markdown marks read, in the same viewer (the description of a plugin is a text file that
    /// is Markdown or plain text, and both are selectable and scroll the same way).
    /// </summary>
    public bool IsPlainText
    {
        get => (bool)GetValue(IsPlainTextProperty);
        set => SetValue(IsPlainTextProperty, value);
    }

    /// <summary>
    /// Gets or sets the size of the body text in device-independent pixels; the headings are scaled from it, and plain text has it too. The font family is the one of the interface.
    /// </summary>
    public double BodyFontSize
    {
        get => (double)GetValue(BodyFontSizeProperty);
        set => SetValue(BodyFontSizeProperty, value);
    }

    // A link that the shell cannot open is not handled; the renderer then ignores the click.
    private static bool OpenInBrowser(Uri uri)
    {
        try
        {
            ShellLauncher.Open(uri.AbsoluteUri);

            return true;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
        {
            return false;
        }
    }

    // Both properties make the content again, so the text is read from the view: for a change of IsPlainText the new value is the flag, not the text.
    private static void OnMarkdownChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var view = (MarkdownView)sender;
        string text = view.GetValue(MarkdownProperty) as string ?? string.Empty;

        MarkdownRenderTheme theme = s_theme with { BodyFontSize = view.BodyFontSize };

        view.Child = text.Length == 0 ? null : view.IsPlainText ? MarkdownRenderer.CreatePlainTextContent(text, theme, s_options) : MarkdownRenderer.CreateContent(text, theme, s_options);
    }
}
