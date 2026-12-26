using Nickelony.Toolkit.LocalPaths;
using System;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Tells that the unsaved text of a document was dropped on purpose.
/// </summary>
/// <param name="documentUri">The document.</param>
internal sealed class DocumentDroppedEventArgs(DocumentUri documentUri) : EventArgs
{
	/// <summary>Gets the document whose unsaved text was dropped.</summary>
	public DocumentUri DocumentUri { get; } = documentUri;
}
