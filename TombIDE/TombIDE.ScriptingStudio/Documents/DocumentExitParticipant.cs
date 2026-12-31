using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Holds up the close of TombIDE while a document has unsaved text: asks what to do with each one.
/// </summary>
/// <remarks>
/// The host awaits the question from the async close of the main window, which cancelled the first close and closes again when the answer is
/// yes, so the question needs no nested message pump. A cancelled question, or a save the user gave up on, keeps TombIDE open with every text
/// still there. The same question is asked before the script folder changes.
/// </remarks>
internal sealed class DocumentExitParticipant(DocumentSession documents, ScriptEditing editing, DocumentCloseConfirmation confirmation) : IStudioCloseParticipant, IStudioUnsavedWorkSource
{
	/// <inheritdoc/>
	public bool HasUnsavedWork => editing.IsRunning || documents.GetModifiedDocuments().Count > 0;

	/// <inheritdoc/>
	public async Task<bool> CanCloseAsync(CancellationToken cancellationToken)
	{
		// A text that an edit is still working on is no unsaved text of the user.
		await editing.WaitAsync(cancellationToken).ConfigureAwait(true);

		return await confirmation.ConfirmAllAsync(documents, cancellationToken).ConfigureAwait(true);
	}
}
