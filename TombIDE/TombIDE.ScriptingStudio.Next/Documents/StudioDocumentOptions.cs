using System;
using System.IO;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Where and how often the documents slice keeps what the user has not saved: the drafts for crash recovery and the autosave.
/// </summary>
/// <param name="DraftsFolder">
/// The folder that holds the drafts of every project, in the user data of the application. Each project gets a sub folder named by a hash of its root
/// (plan T46: a draft is private text that must not travel in a shared or zipped project, so it never lives in <c>.tide</c>).
/// </param>
/// <param name="DraftDelay">How long a document must be quiet before its draft is written.</param>
/// <param name="AutosaveDelay">How long a document must be quiet before the autosaver saves it, when the setting is on.</param>
public sealed record StudioDocumentOptions(string DraftsFolder, TimeSpan DraftDelay, TimeSpan AutosaveDelay)
{
	/// <summary>
	/// Gets the options of the application: <c>%LocalAppData%\TombIDE\drafts</c>, a draft half a second after the typing paused, an autosave two seconds after.
	/// </summary>
	public static StudioDocumentOptions Default { get; } = new(
		Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TombIDE", "drafts"),
		TimeSpan.FromMilliseconds(500),
		TimeSpan.FromSeconds(2.0));
}
