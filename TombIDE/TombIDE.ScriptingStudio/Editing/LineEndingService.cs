using Nickelony.CodeKit.Editor;
using Nickelony.CodeKit.Editor.Editing;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The line endings of a document as the user sets them from the status bar (owner feedback 2): every line ending of the text becomes one style, in one undo step, and the
/// document records the style, so the file is written with it.
/// </summary>
/// <remarks>
/// A text that has no line ending yet has nothing to convert; the choice then sets the ending that the editor inserts for the first new line, and the service keeps the handle of that
/// choice with the editor, so a later choice replaces it. The ending of a file is never changed except by this choice (a save keeps the endings of the text as they are).
/// </remarks>
/// <param name="documents">The documents whose editors are converted.</param>
internal sealed class LineEndingService(DocumentSession documents)
{
	// The choice of the ending of a text that has none lasts as long as its editor; the handle of the last choice is kept with the editor, and the next choice ends it first.
	private readonly ConditionalWeakTable<ScriptEditorView, IDisposable> _choices = new();

	/// <summary>
	/// The styles that the menu offers; <see cref="LineTerminatorStyle.Cr"/> is a classic Mac style that no script of this editor uses.
	/// </summary>
	public static readonly LineTerminatorStyle[] Styles = [LineTerminatorStyle.Lf, LineTerminatorStyle.CrLf];

	/// <summary>
	/// Makes every line ending of the document of a view the given style.
	/// </summary>
	/// <param name="view">The editor whose text is converted.</param>
	/// <param name="style">The style every line ending takes.</param>
	/// <returns>
	/// <see langword="true"/> when the text changed; <see langword="false"/> when every ending had the style already, the text has none yet, or the editor is read-only.
	/// </returns>
	public async Task<bool> ConvertAsync(ScriptEditorView view, LineTerminatorStyle style)
	{
		// A read-only editor, such as a library stub, keeps its text and its endings; a style that is no terminator (mixed or none) is none to convert to.
		if (view.Editor.IsReadOnly || style.ToTerminator() is not { } terminator)
			return false;

		CodeEditor editor = view.Editor.GetCodeEditor();

		if (editor.ConvertLineTerminators(terminator))
		{
			// The view publishes once typing pauses, so the document records the style at once only when asked.
			if (view.DocumentUri is { } documentUri)
				_ = await documents.Coordinator.PublishPendingEditsAsync(documentUri).ConfigureAwait(true);

			return true;
		}

		if (view.Editor.Document.LineCount == 1)
		{
			if (_choices.TryGetValue(view, out IDisposable? previous))
			{
				previous.Dispose();

				_ = _choices.Remove(view);
			}

			_choices.Add(view, editor.UseLineTerminator(terminator));
		}

		return false;
	}
}
