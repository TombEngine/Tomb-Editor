using Nickelony.Toolkit.LocalPaths;
using System;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Tells that the user is about to save a document.
/// </summary>
/// <param name="documentUri">The document.</param>
internal sealed class DocumentSavingEventArgs(DocumentUri documentUri) : EventArgs
{
	/// <summary>Gets the document that is about to be written.</summary>
	public DocumentUri DocumentUri { get; } = documentUri;
}
