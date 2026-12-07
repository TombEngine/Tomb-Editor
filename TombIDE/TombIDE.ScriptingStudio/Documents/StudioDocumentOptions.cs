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
/// <param name="WatchDebounce">How long changes of files on disk are collected before they are reported (a program that saves writes more than once).</param>
public sealed record StudioDocumentOptions(string DraftsFolder, TimeSpan DraftDelay, TimeSpan AutosaveDelay, TimeSpan WatchDebounce)
{
	private readonly TimeSpan _watchRootRetry = TimeSpan.FromSeconds(5.0);

	/// <summary>
	/// Gets how often the start of the watcher is tried again while the script folder does not exist, so a folder that comes back (a rename and a rename back, a checkout) is followed again;
	/// defaults to five seconds.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value is zero or negative (the watcher refuses it, which would stop the start of the studio).</exception>
	public TimeSpan WatchRootRetry
	{
		get => _watchRootRetry;
		init
		{
			ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);

			_watchRootRetry = value;
		}
	}

	/// <summary>
	/// Gets the options of the application: <c>%LocalAppData%\TombIDE\drafts</c>, a draft half a second after the typing paused, an autosave two seconds after, file changes collected for a quarter of a second.
	/// </summary>
	public static StudioDocumentOptions Default { get; } = new(
		Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TombIDE", "drafts"),
		TimeSpan.FromMilliseconds(500),
		TimeSpan.FromSeconds(2.0),
		TimeSpan.FromMilliseconds(250));
}
