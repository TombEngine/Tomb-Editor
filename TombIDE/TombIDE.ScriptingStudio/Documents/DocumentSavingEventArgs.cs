using Nickelony.Toolkit.LocalPaths;
using System;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Tells that the user is about to save a document.
/// </summary>
/// <param name="documentUri">The document.</param>
/// <param name="destinationPath">The full path of the file the save writes when it is another file than the one of the document (Save As), or <see langword="null"/>.</param>
internal sealed class DocumentSavingEventArgs(DocumentUri documentUri, string? destinationPath = null) : EventArgs
{
	/// <summary>Gets the document that is about to be written.</summary>
	public DocumentUri DocumentUri { get; } = documentUri;

	/// <summary>Gets the full path of the new file of a Save As, or <see langword="null"/> when the save writes the file of the document.</summary>
	public string? DestinationPath { get; } = destinationPath;

	/// <summary>Gets the path of the file that the save writes, whose <c>.editorconfig</c> files apply to the text: the destination of a Save As, otherwise the file of the document, or <see langword="null"/> for a document with no file.</summary>
	public string? FilePath => DestinationPath ?? DocumentUri.LocalPath;
}
