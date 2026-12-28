using NLog;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Recents;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// Keeps the list of projects in step with a project that got another file.
/// </summary>
public static class RecentProjectSteps
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Puts the new file of a renamed project in the place of the old one. A list that cannot be written does not undo the rename: the reason is logged.
	/// </summary>
	/// <param name="recents">The list of projects.</param>
	/// <param name="oldFile">The project file before the rename.</param>
	/// <param name="newFile">The project file after the rename.</param>
	/// <param name="cancellationToken">A token that cancels the change of the list.</param>
	/// <returns>A task that ends when the list has the new file.</returns>
	public static async Task FollowRenameAsync(this IRecentProjectsStore recents, string oldFile, string newFile, CancellationToken cancellationToken = default)
	{
		// Ordinal: a rename that changes only the case of the file or the folder is followed too, so that the list shows the new spelling.
		if (string.Equals(oldFile, newFile, StringComparison.Ordinal))
			return;

		try
		{
			_ = await recents.ReplaceAsync(oldFile, newFile, cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The list of projects could not follow the renamed project {0}.", newFile);
		}
	}
}
