using Nickelony.CodeKit.Markdown;
using Nickelony.CodeKit.Markdown.Wpf;
using System.Windows;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The look and the texts that the popups of one editor share: the Markdown theme of the hover, signature help and completion
/// tooltips, and the labels. The editor changes the theme at run time and the next popup uses it.
/// </summary>
internal sealed class ScriptEditorPresentation(ScriptEditorLabels labels)
{
	/// <summary>
	/// Gets the labels the editor host creates itself.
	/// </summary>
	public ScriptEditorLabels Labels { get; } = labels;

	/// <summary>
	/// Gets or sets the theme the Markdown of the popups is rendered with.
	/// </summary>
	public MarkdownRenderTheme MarkdownTheme { get; set; } = MarkdownRenderTheme.Default;

	/// <summary>
	/// Gets or sets what colours the fenced code of the Markdown, or <see langword="null"/> to leave the code to the renderer.
	/// </summary>
	public CodeBlockHighlightingInstaller? CodeBlocks { get; set; }

	/// <summary>
	/// Renders Markdown for a popup with the current theme.
	/// </summary>
	/// <param name="markdown">The Markdown text.</param>
	/// <param name="options">The render options, or <see langword="null"/> for the defaults.</param>
	/// <returns>The element to show in the popup.</returns>
	public FrameworkElement RenderMarkdown(string markdown, MarkdownRenderOptions? options = null)
		=> MarkdownRenderer.CreateContent(markdown, MarkdownTheme, options, CodeBlocks);
}
