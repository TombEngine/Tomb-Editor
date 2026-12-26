using ICSharpCode.AvalonEdit;
using Nickelony.CodeKit.Editor.LineStatus;
using Nickelony.CodeKit.Editor.Wpf.LineStatus;
using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The change markers of one editor: a bar in the margin beside every line that differs from the text of the file.
/// </summary>
/// <remarks>
/// The baseline follows the saved text that the document view reports, so a save, a reload and a reopen move it without a call
/// from the application. While the view has no saved text (it is not opened through the store) every line counts as changed.
/// </remarks>
internal sealed class ChangeMarkerFeature : IDisposable
{
	private readonly TextEditor _editor;
	private readonly UnsavedChangesTracker _tracker;
	private readonly ChangeMarkerMargin _margin;

	public ChangeMarkerFeature(TextEditor editor, ISavedTextSource savedText)
	{
		_editor = editor;
		_tracker = new UnsavedChangesTracker(() => editor.Document);
		_margin = new ChangeMarkerMargin(_tracker);

		editor.TextArea.LeftMargins.Add(_margin);

		_tracker.Follow(savedText);
	}

	/// <summary>
	/// Gets the one-based numbers of the lines that differ from the saved text, in ascending order.
	/// </summary>
	public IReadOnlyList<int> Lines => _tracker.GetMarkedLineNumbers();

	/// <summary>
	/// Gets the source of the changed lines, which the overview ruler marks.
	/// </summary>
	public ILineStatusSource Source => _tracker;

	/// <inheritdoc/>
	public void Dispose()
	{
		_editor.TextArea.LeftMargins.Remove(_margin);
		_tracker.Dispose();
	}
}
