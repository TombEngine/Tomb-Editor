using Nickelony.CodeKit.Documents.Views.History;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.Undo;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;

/// <summary>
/// The undo step of one change of the string table, which replaces the text of the document that its history belongs to now.
/// </summary>
/// <remarks>
/// "Save As" and a rename move the history to the new file, but a text entry keeps the file that it was made for. Undoing such an entry would write the
/// file from before, which is no longer the one in the table. This step therefore asks its history for the document on every use.
/// </remarks>
/// <param name="histories">The histories of the documents.</param>
/// <param name="history">The history that holds the step.</param>
/// <param name="description">The text of the step.</param>
/// <param name="before">The text of the document before the change.</param>
/// <param name="after">The text after it.</param>
internal sealed class StringTableUndoEntry(DocumentHistoryTracker histories, UndoHistory history, string description, string before, string after) : IUndoEntry
{
	private DocumentUri? _documentUri;
	private IUndoEntry? _entry;

	/// <inheritdoc/>
	public string Description { get; } = description;

	/// <inheritdoc/>
	public ValueTask<UndoReadiness> CheckUndoAsync(CancellationToken cancellationToken)
		=> FindEntry().CheckUndoAsync(cancellationToken);

	/// <inheritdoc/>
	public ValueTask<UndoReadiness> CheckRedoAsync(CancellationToken cancellationToken)
		=> FindEntry().CheckRedoAsync(cancellationToken);

	/// <inheritdoc/>
	public ValueTask UndoAsync(CancellationToken cancellationToken)
		=> FindEntry().UndoAsync(cancellationToken);

	/// <inheritdoc/>
	public ValueTask RedoAsync(CancellationToken cancellationToken)
		=> FindEntry().RedoAsync(cancellationToken);

	private IUndoEntry FindEntry()
	{
		var documentUri = (DocumentUri)history.Key;

		if (_entry is null || documentUri != _documentUri)
		{
			_documentUri = documentUri;
			_entry = histories.CreateTextEntry(documentUri, Description, before, after);
		}

		return _entry;
	}
}
