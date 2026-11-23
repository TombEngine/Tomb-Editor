using ICSharpCode.AvalonEdit;
using Nickelony.CodeKit.Editor.Wpf.FindReplace;
using Nickelony.CodeKit.Editor.Wpf.Themes;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Localization;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// Draws the description of a reference (plan T18): the view of the reference split. Plain text today; a renderer of Markdown can take its place without a change of
/// the tab that holds it.
/// </summary>
internal interface IReferenceDescriptionRenderer
{
	/// <summary>
	/// Makes the view of a description.
	/// </summary>
	/// <param name="text">The text of the description.</param>
	/// <returns>The view.</returns>
	UIElement Render(string text);
}

/// <summary>
/// The plain-text renderer: the text wraps at the width of the tab, keeps its line breaks and its indentation, can be selected and copied, and is searched with Ctrl+F
/// (the find bar of the editor, in a read-only view).
/// </summary>
/// <remarks>
/// The view is the editor control of the studio in a read-only state, so the text has the font, the colours and the selection of the code beside it, and the find bar is the
/// one of the code editors.
/// </remarks>
internal sealed class PlainTextReferenceDescriptionRenderer(ControlStrings strings) : IReferenceDescriptionRenderer
{
	/// <inheritdoc/>
	public UIElement Render(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		var editor = new TextEditor
		{
			IsReadOnly = true,
			WordWrap = true,
			ShowLineNumbers = false,
			FontFamily = new FontFamily("Consolas"),
			FontSize = 13.0,
			Padding = new Thickness(8, 6, 8, 6),
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Text = text
		};

		EditorSurface.ApplyStyle(editor);

		var findBar = new FindBar(editor)
		{
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0, 0, 24, 0),
			Labels = strings.Fill(Nickelony.CodeKit.Editor.FindReplace.FindBarLabels.Default)
		};

		var host = new Grid();

		host.Children.Add(editor);
		host.Children.Add(findBar);

		return host;
	}
}
