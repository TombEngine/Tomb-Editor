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
/// finds its severity and its link by its number. It also colors the rows, from the keys of the editor theme.
/// </summary>
/// <remarks>
/// <para>
/// A line that is added is appended, the lines that the cap drops are cut off the top in one edit, and a clear empties the document. Any other change reads the whole list again.
/// The colors are read from the resources each time a row is drawn, so a palette change shows after a redraw of the text view, which <see cref="Refresh"/> asks for.
/// </para>
/// <para>
/// The surface is read-only for undo too: the document keeps no undo history (it would hold every line ever written, and an undo would take a row out of the document that the
/// list still has, so row n would no longer be line n), which leaves AvalonEdit's Undo and Redo commands with nothing to do.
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

		// With no history, AvalonEdit's own Undo and Redo are commands that cannot run, so Ctrl+Z and Ctrl+Y do nothing here. The surface is not marked as an editor of the studio
		// (EditorKeyScope), because the studio's undo is the undo of the active document, which is another one.
		editor.Document.UndoStack.SizeLimit = 0;

		editor.TextArea.TextView.LineTransformers.Add(_colorizer);
		// A weak subscription, so a surface that nobody disposed does not keep its editor (and the pane around it) alive through the list of a service that outlives it.
		CollectionChangedEventManager.AddHandler(output.Lines, HandleLinesChanged);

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

		return line is { HasLink: true } && column - 1 >= line.LinkStart && column - 1 < line.LinkStart + line.LinkLength ? line : null;
	}

	/// <summary>
	/// Draws the rows again, after the palette changed.
	/// </summary>
	public void Refresh()
		=> _editor.TextArea.TextView.Redraw();

	/// <inheritdoc/>
	public void Dispose()
	{
		CollectionChangedEventManager.RemoveHandler(_output.Lines, HandleLinesChanged);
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

			case NotifyCollectionChangedAction.Remove when e.OldStartingIndex == 0 && e.OldItems is { Count: > 0 } removed:
				// The oldest lines go in one edit: up to the start of the first row that stays.
				document.Remove(0, removed.Count >= document.LineCount ? document.TextLength : document.GetLineByNumber(removed.Count + 1).Offset);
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

			if (entry.HasLink && entry.LinkStart + entry.LinkLength <= line.Length)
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
