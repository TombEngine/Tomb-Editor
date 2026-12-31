using NLog;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.LevelManager;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// Reads, adds and removes what the scripts of an open project hold about a level: its script entry and its string.
/// </summary>
/// <remarks>
/// The Scripting Studio of the project writes the scripts. A studio that fails throws, and the caller tells of it.
/// </remarks>
public static class LevelScriptSteps
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Reads what the scripts hold about a level.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the reading.</param>
	/// <returns>Whether the level has an entry and a string; both are <see langword="false"/> for a project without a studio.</returns>
	public static async Task<LevelScriptStatus> ReadAsync(ProjectSessionViewModel session, string levelName, CancellationToken cancellationToken = default)
		=> session.Studio is null
			? new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: false)
			: await session.ScriptRequests.GetLevelStatusAsync(levelName, cancellationToken).ConfigureAwait(true);

	/// <summary>
	/// Works out whether TombIDE could rename a level in the scripts and remove it from them, without changing anything.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the reading.</param>
	/// <returns>Whether each change is possible; both are <see langword="false"/> for a project without a studio.</returns>
	public static async Task<(bool CanRename, bool CanRemove)> CheckChangesAsync(ProjectSessionViewModel session, string levelName, CancellationToken cancellationToken = default)
		=> session.Studio is null ? (false, false) : await session.ScriptRequests.CheckLevelChangesAsync(levelName, cancellationToken).ConfigureAwait(true);

	/// <summary>
	/// Adds the entry and the string of a level that has neither. A second entry would be a duplicate, which the engine reads twice.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="registration">What the scripts get.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>What became of it, with what the scripts held before.</returns>
	public static async Task<LevelScriptChange> AddAsync(ProjectSessionViewModel session, ScriptRegistration registration, CancellationToken cancellationToken = default)
	{
		if (session.Studio is null)
			return new LevelScriptChange(LevelScriptChangeKind.NoStudio);

		LevelScriptStatus before = await ReadAsync(session, registration.LevelName, cancellationToken).ConfigureAwait(true);

		if (before.ScriptEntryDefined || before.StringDefined)
			return new LevelScriptChange(LevelScriptChangeKind.AlreadyThere) { Before = before };

		if (!await session.ScriptRequests.RegisterLevelAsync(registration, cancellationToken).ConfigureAwait(true))
			return new LevelScriptChange(LevelScriptChangeKind.NoPlace) { Before = before };

		s_logger.Info("Added the script entry of the level {0} of {1}.", registration.LevelName, session.Name);

		return new LevelScriptChange(LevelScriptChangeKind.Done) { Before = before };
	}

	/// <summary>
	/// Removes the entry and the string of a level. Only what surely belongs to the level goes, so something can be left.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="levelName">The name of the level, as the scripts have it. The project does not need to have the level any more.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>What became of it, with what the scripts held before.</returns>
	public static async Task<LevelScriptChange> RemoveAsync(ProjectSessionViewModel session, string levelName, CancellationToken cancellationToken = default)
	{
		if (session.Studio is null)
			return new LevelScriptChange(LevelScriptChangeKind.NoStudio);

		LevelScriptStatus before = await ReadAsync(session, levelName, cancellationToken).ConfigureAwait(true);

		if (!before.ScriptEntryDefined && !before.StringDefined)
			return new LevelScriptChange(LevelScriptChangeKind.NothingThere) { Before = before };

		// The status does not tell whether something was removed: it stays the same when other code of the scripts has the name too.
		if (!await session.ScriptRequests.RemoveLevelAsync(levelName, cancellationToken).ConfigureAwait(true))
			return new LevelScriptChange(LevelScriptChangeKind.NotRemovable) { Before = before };

		s_logger.Info("Removed the script entry of the level {0} of {1}.", levelName, session.Name);

		return new LevelScriptChange(LevelScriptChangeKind.Done) { Before = before };
	}
}

/// <summary>
/// What became of a change of the script entry of a level.
/// </summary>
/// <param name="Kind">Whether the scripts were changed, or why not.</param>
public sealed record LevelScriptChange(LevelScriptChangeKind Kind)
{
	/// <summary>Gets what the scripts held about the level before.</summary>
	public LevelScriptStatus Before { get; init; } = new(ScriptEntryDefined: false, StringDefined: false);
}

/// <summary>
/// Whether the script entry of a level was changed.
/// </summary>
public enum LevelScriptChangeKind
{
	/// <summary>The scripts were changed.</summary>
	Done,

	/// <summary>The project has no Scripting Studio, which writes the scripts.</summary>
	NoStudio,

	/// <summary>The scripts have no place where an entry can be added, because a file is missing or is not as the studio expects it.</summary>
	NoPlace,

	/// <summary>The scripts have the entry or the string of the level already.</summary>
	AlreadyThere,

	/// <summary>The scripts have neither an entry nor a string of the level.</summary>
	NothingThere,

	/// <summary>What is there cannot be told apart from the rest of the scripts: it is only a string, other code uses it, or several levels have the name.</summary>
	NotRemovable
}
