using Nickelony.Toolkit.LocalPaths;
using System;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Tells that a document was written to its file.
/// </summary>
/// <param name="documentUri">The document.</param>
/// <param name="origin">Who saved it.</param>
internal sealed class DocumentSavedEventArgs(DocumentUri documentUri, DocumentSaveOrigin origin) : EventArgs
{
	/// <summary>Gets the document that was written.</summary>
	public DocumentUri DocumentUri { get; } = documentUri;

	/// <summary>Gets who saved the document.</summary>
	public DocumentSaveOrigin Origin { get; } = origin;
}
