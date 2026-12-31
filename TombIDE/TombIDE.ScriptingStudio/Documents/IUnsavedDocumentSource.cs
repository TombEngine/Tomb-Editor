using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Tells which files are open in the studio with changes that are not saved. The source of the text of the documents (<c>IDocumentSnapshotSource</c>) offers it when it knows the open
/// documents, and the requests of the host ask for it by type, as they ask an engine integration for its optional interfaces.
/// </summary>
internal interface IUnsavedDocumentSource
{
	/// <summary>
	/// Tells whether a file is open with unsaved changes.
	/// </summary>
	/// <param name="filePath">The path of the file.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns><see langword="true"/> when the file is open in an editor and its text differs from the file.</returns>
	Task<bool> HasUnsavedChangesAsync(string filePath, CancellationToken cancellationToken = default);
}
