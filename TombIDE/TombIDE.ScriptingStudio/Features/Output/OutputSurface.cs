using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Text.Diagnostics;
using System;
using System.Collections.Specialized;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace TombIDE.ScriptingStudio.Features.Output;

/// <summary>
/// Keeps the document of a read-only editor in step with the lines of the output: the row of the document at index <c>n</c> is the line <c>n</c> of the list, so a row
/// finds its severity and its link by its number. It also colours the rows, from the keys of the editor theme.
/// </summary>
/// <remarks>
/// <para>
/// A line that is added is appended, a line that the cap drops is cut off the top, and a clear empties the document. Any other change reads the whole list again. The colours are
/// read from the resources each time a row is drawn, so a palette change shows after a redraw of the text view, which <see cref="Refresh"/> asks for.
/// </para>
/// </remarks>
internal sealed class OutputSurface : IDisposable
{
	private readonly TextEditor _editor;
	private readonly OutputService _output;
	private readonly Colorizer _colorizer;

	/// <summary>
	/// Initializes a new instance of the <see cref="OutputSurface"/> class.
	/// </summary>
	/// <param name="editor">The editor that shows the output.</param>
	/// <param name="output">The lines of the output.</param>
	public OutputSurface(TextEditor editor, OutputService output)
	{
		_editor = editor;
		_output = output;
		_colorizer = new Colorizer(output);

		editor.TextArea.TextView.LineTransformers.Add(_colorizer);
		output.Lines.CollectionChanged += HandleLinesChanged;

		Rebuild();
	}

	/// <summary>
	/// Gets the line of the output that a row of the document shows.
	/// </summary>
	/// <param name="lineNumber">The one-based number of the row.</param>
	/// <returns>The line, or <see langword="null"/> for a number outside the list.</returns>
	public OutputLine? GetLine(int lineNumber)
		=> lineNumber >= 1 && lineNumber <= _output.Lines.Count ? _output.Lines[lineNumber - 1] : null;

	/// <summary>
	/// Gets the line that has a link at a place in the text, or <see langword="null"/> when the place is not on a link.
	/// </summary>
	/// <param name="lineNumber">The one-based number of the row.</param>
	/// <param name="column">The one-based column.</param>
	/// <returns>The line.</returns>
	public OutputLine? GetLinkAt(int lineNumber, int column)
	{
		OutputLine? line = GetLine(lineNumber);

		return line is { Target: not null, LinkLength: > 0 } && column - 1 >= line.LinkStart && column - 1 < line.LinkStart + line.LinkLength ? line : null;
	}

	/// <summary>
	/// Draws the rows again, after the palette changed.
	/// </summary>
	public void Refresh()
		=> _editor.TextArea.TextView.Redraw();

	/// <inheritdoc/>
	public void Dispose()
	{
		_output.Lines.CollectionChanged -= HandleLinesChanged;
		_editor.TextArea.TextView.LineTransformers.Remove(_colorizer);
	}

	private void HandleLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		TextDocument document = _editor.Document;

		switch (e.Action)
		{
			case NotifyCollectionChangedAction.Add when e.NewItems is not null && e.NewStartingIndex + e.NewItems.Count == _output.Lines.Count:
				for (int i = 0; i < e.NewItems.Count; i++)
				{
					var line = (OutputLine)e.NewItems[i]!;

					document.Insert(document.TextLength, e.NewStartingIndex + i == 0 ? line.Text : "\n" + line.Text);
				}

				break;

			case NotifyCollectionChangedAction.Remove when e.OldStartingIndex == 0 && e.OldItems?.Count == 1:
				DocumentLine first = document.GetLineByNumber(1);

				document.Remove(first.Offset, first.TotalLength);
				break;

			case NotifyCollectionChangedAction.Reset when _output.Lines.Count == 0:
				document.Text = string.Empty;
				break;

			default:
				Rebuild();
				break;
		}
	}

	private void Rebuild()
		=> _editor.Document.Text = string.Join("\n", _output.Lines.Select(static line => line.Text));

	private sealed class Colorizer(OutputService output) : DocumentColorizingTransformer
	{
		protected override void ColorizeLine(DocumentLine line)
		{
			int index = line.LineNumber - 1;

			if (index >= output.Lines.Count || line.Length == 0)
				return;

			OutputLine entry = output.Lines[index];

			if (entry.IsSeparator)
			{
				Brush? muted = Find(EditorResourceKeys.EditorSurfaceLineNumbersForeground);

				ChangeLinePart(line.Offset, line.EndOffset, element =>
				{
					element.TextRunProperties.SetForegroundBrush(muted);
					element.TextRunProperties.SetTypeface(new Typeface(element.TextRunProperties.Typeface.FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal));
				});

				return;
			}

			Brush? severity = entry.Severity switch
			{
				DiagnosticSeverity.Error => Find(EditorResourceKeys.DiagnosticsRendererErrorBrush),
				DiagnosticSeverity.Warning => Find(EditorResourceKeys.DiagnosticsRendererWarningBrush),
				DiagnosticSeverity.Hint => Find(EditorResourceKeys.EditorSurfaceLineNumbersForeground),
				_ => null
			};

			if (severity is not null)
				ChangeLinePart(line.Offset, line.EndOffset, element => element.TextRunProperties.SetForegroundBrush(severity));

			if (entry.Target is not null && entry.LinkLength > 0 && entry.LinkStart + entry.LinkLength <= line.Length)
			{
				Brush? link = Find(EditorResourceKeys.EditorSurfaceLinkForeground);

				ChangeLinePart(line.Offset + entry.LinkStart, line.Offset + entry.LinkStart + entry.LinkLength, element =>
				{
					if (link is not null)
						element.TextRunProperties.SetForegroundBrush(link);

					element.TextRunProperties.SetTextDecorations(TextDecorations.Underline);
				});
			}
		}

		private static Brush? Find(object key)
			=> Application.Current?.TryFindResource(key) as Brush;
	}
}
