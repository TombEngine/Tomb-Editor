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
/// <param name="DraftDelay">How long a document must be quiet before its draft is written; zero or more.</param>
/// <param name="AutosaveDelay">How long a document must be quiet before the autosaver saves it, when the setting is on; more than zero.</param>
/// <param name="WatchDebounce">How long changes of files on disk are collected before they are reported (a program that saves writes more than once); more than zero.</param>
/// <remarks>
/// The delays are checked with the bounds of the library options that they feed, so that a value that the library refuses fails where it is set and not in a startup step of the studio:
/// an <see cref="ArgumentOutOfRangeException"/> from the constructor, or from the <see langword="with"/> expression that changes one.
/// </remarks>
public sealed record StudioDocumentOptions(string DraftsFolder, TimeSpan DraftDelay, TimeSpan AutosaveDelay, TimeSpan WatchDebounce)
{
	private readonly TimeSpan _draftDelay = NotNegative(DraftDelay, nameof(DraftDelay));
	private readonly TimeSpan _autosaveDelay = Positive(AutosaveDelay, nameof(AutosaveDelay));
	private readonly TimeSpan _watchDebounce = Positive(WatchDebounce, nameof(WatchDebounce));
	private readonly TimeSpan _watchRootRetry = TimeSpan.FromSeconds(5.0);

	/// <summary>Gets how long a document must be quiet before its draft is written; zero or more.</summary>
	/// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
	public TimeSpan DraftDelay
	{
		get => _draftDelay;
		init => _draftDelay = NotNegative(value, nameof(DraftDelay));
	}

	/// <summary>Gets how long a document must be quiet before the autosaver saves it, when the setting is on; more than zero.</summary>
	/// <exception cref="ArgumentOutOfRangeException">The value is zero or negative.</exception>
	public TimeSpan AutosaveDelay
	{
		get => _autosaveDelay;
		init => _autosaveDelay = Positive(value, nameof(AutosaveDelay));
	}

	/// <summary>Gets how long changes of files on disk are collected before they are reported (a program that saves writes more than once); more than zero.</summary>
	/// <exception cref="ArgumentOutOfRangeException">The value is zero or negative.</exception>
	public TimeSpan WatchDebounce
	{
		get => _watchDebounce;
		init => _watchDebounce = Positive(value, nameof(WatchDebounce));
	}

	/// <summary>
	/// Gets how often the start of the watcher is tried again while the script folder does not exist, so a folder that comes back (a rename and a rename back, a checkout) is followed again;
	/// defaults to five seconds.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value is zero or negative (the watcher refuses it, which would stop the start of the studio).</exception>
	public TimeSpan WatchRootRetry
	{
		get => _watchRootRetry;
		init => _watchRootRetry = Positive(value, nameof(WatchRootRetry));
	}

	/// <summary>
	/// Gets the options of the application: <c>%LocalAppData%\TombIDE\drafts</c>, a draft half a second after the typing paused, an autosave two seconds after, file changes collected for a quarter of a second.
	/// </summary>
	public static StudioDocumentOptions Default { get; } = new(
		Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TombIDE", "drafts"),
		TimeSpan.FromMilliseconds(500),
		TimeSpan.FromSeconds(2.0),
		TimeSpan.FromMilliseconds(250));

	private static TimeSpan NotNegative(TimeSpan value, string name)
		=> value < TimeSpan.Zero ? throw new ArgumentOutOfRangeException(name, value, "The delay must not be negative.") : value;

	private static TimeSpan Positive(TimeSpan value, string name)
		=> value <= TimeSpan.Zero ? throw new ArgumentOutOfRangeException(name, value, "The delay must be more than zero.") : value;
}
