using Nickelony.CodeKit.Editor.Wpf;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace TombIDE.ScriptingStudio.Features.Results;

/// <summary>
/// The text of a match row: the line with the match drawn in the find-match colour of the editor theme, which follows a change of palette.
/// </summary>
internal sealed class HighlightedTextBlock : TextBlock
{
	/// <summary>
	/// Identifies the <see cref="Segments"/> property.
	/// </summary>
	public static readonly DependencyProperty SegmentsProperty = DependencyProperty.Register(
		nameof(Segments),
		typeof(ResultMatchText),
		typeof(HighlightedTextBlock),
		new PropertyMetadata(null, static (d, e) => ((HighlightedTextBlock)d).Rebuild((ResultMatchText?)e.NewValue)));

	/// <summary>
	/// Gets or sets the text and the part of it to mark.
	/// </summary>
	public ResultMatchText? Segments
	{
		get => (ResultMatchText?)GetValue(SegmentsProperty);
		set => SetValue(SegmentsProperty, value);
	}

	private void Rebuild(ResultMatchText? text)
	{
		Inlines.Clear();

		if (text is null)
			return;

		if (text.Length == 0)
		{
			Inlines.Add(new Run(text.Text));

			return;
		}

		var match = new Run(text.Match);

		match.SetResourceReference(TextElement.BackgroundProperty, EditorResourceKeys.FindMatchRendererMatchBrush);

		Inlines.Add(new Run(text.Before));
		Inlines.Add(match);
		Inlines.Add(new Run(text.After));
	}
}
