using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.LevelManager;
using TombIDE.Presentation.Shell.Studio;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// Reads what the scripts hold about a level where a studio that cannot answer must not stop the work: before the Rename Level dialog, which then offers no rename of the entries, and
/// after a change of a level that is made whatever the scripts say.
/// </summary>
public static class LevelScriptStatusReader
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Asks the studio what the scripts hold about a level, and reads a studio that fails as one whose scripts hold nothing about it.
	/// </summary>
	/// <param name="requests">The script requests of the session.</param>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>Whether the level has a script entry and a string; both <see langword="false"/> when the studio could not say (the reason is logged).</returns>
	public static async Task<LevelScriptStatus> ReadOrNothingAsync(ISessionScriptRequests requests, string levelName, CancellationToken cancellationToken = default)
	{
		try
		{
			return await requests.GetLevelStatusAsync(levelName, cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			s_logger.Warn(exception, "The Scripting Studio could not say what the scripts hold about {0}.", levelName);

			return new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: false);
		}
	}
}
