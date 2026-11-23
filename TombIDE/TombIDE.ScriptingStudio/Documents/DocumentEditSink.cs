using Nickelony.CodeKit.LanguageFeatures.Editing;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Automation;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// The sink of the script requests: applies their edits through the one workspace edit applier of the documents, so an edit over open and closed
/// files is one undo step and the files no tab shows are written.
/// </summary>
/// <remarks>
/// A request that cannot be applied fails with an <see cref="InvalidOperationException"/> that names the reason, so ProjectMaster sees the failure
/// instead of a silent loss. Saving what the apply wrote is an automation save (it never triggers build on save). The finishing rules of the silent actions
/// (parity inventory 10): a file that was not open is saved and released, a file that was open and clean is saved, and a file with unsaved text of the user
/// keeps the change unsaved.
/// </remarks>
internal sealed class DocumentEditSink(DocumentSession documents) : IWorkspaceEditSink
{
	/// <inheritdoc/>
	public async Task ApplyAsync(WorkspaceEdit edit, string description, CancellationToken cancellationToken)
	{
		DocumentEditResult result = await documents.ApplyEditAsync(edit, description, cancellationToken, saveOpenCleanDocuments: true).ConfigureAwait(true);

		if (!result.Succeeded)
			throw new InvalidOperationException(result.Failure ?? "The edit could not be applied.");
	}
}
