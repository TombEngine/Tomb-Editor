using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Holds up the close of TombIDE while a document has unsaved text: asks what to do with each one (plan T40, parity inventory 12).
/// </summary>
/// <remarks>
/// The host awaits the question from the async close of the main window, which cancelled the first close and closes again when the answer is
/// yes, so the question needs no nested message pump. A cancelled question, or a save the user gave up on, keeps TombIDE open with every text
/// still there. The same question is asked before the script folder changes.
/// </remarks>
internal sealed class DocumentExitParticipant(DocumentSession documents, DocumentCloseConfirmation confirmation) : IStudioCloseParticipant, IStudioUnsavedWorkSource
{
	/// <inheritdoc/>
	public bool HasUnsavedWork => documents.GetModifiedDocuments().Count > 0;

	/// <inheritdoc/>
	public Task<bool> CanCloseAsync(CancellationToken cancellationToken)
		=> confirmation.ConfirmAllAsync(documents, cancellationToken);
}
