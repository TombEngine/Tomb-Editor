using Nickelony.CodeKit.Documents.FileSystem;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// What a save did.
/// </summary>
internal enum DocumentSessionSaveOutcome
{
	/// <summary>The file was written (a document with no unsaved text counts: there was nothing to write).</summary>
	Saved,

	/// <summary>The file changed on disk since the document read it, so nothing was written.</summary>
	Conflict,

	/// <summary>The file could not be written.</summary>
	Failed,

	/// <summary>An editor holds text that it could not publish, so the document was not written.</summary>
	HeldBack,

	/// <summary>The session does not track the document.</summary>
	NotTracked,

	/// <summary>The text holds a character that the encoding of the file cannot store, so nothing was written (<see cref="DocumentSessionSaveResult.Character"/> names it).</summary>
	Unencodable,

	/// <summary>The document has another text than the one that was to be written, so nothing was written.</summary>
	Outdated
}

/// <summary>
/// The result of saving a document.
/// </summary>
/// <param name="Outcome">What the save did.</param>
/// <param name="Reason">The reason in the words of the store (outcome and failure code), for the log and the retry question; <see langword="null"/> when the file was written.</param>
/// <param name="Character">The character that the encoding cannot store, for <see cref="DocumentSessionSaveOutcome.Unencodable"/>.</param>
/// <param name="Encoding">The encoding that cannot store it, for <see cref="DocumentSessionSaveOutcome.Unencodable"/>.</param>
/// <param name="ObservedStamp">The stamp of the file as the save found it, for <see cref="DocumentSessionSaveOutcome.Conflict"/>: the user's choice to overwrite or reload names it, so a file that changed again meanwhile is not touched.</param>
internal sealed record DocumentSessionSaveResult(DocumentSessionSaveOutcome Outcome, string? Reason = null, UnencodableCharacter? Character = null, string? Encoding = null, FileStamp? ObservedStamp = null)
{
	/// <summary>Gets a value indicating whether the file was written.</summary>
	public bool Succeeded => Outcome == DocumentSessionSaveOutcome.Saved;
}
