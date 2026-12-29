using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core;
using TombIDE.Core.Recents;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// Reads the list of projects with what the files say, and keeps it in step with a project that got another file.
/// </summary>
public static class RecentProjectSteps
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Lists the projects of the start page with what their files say.
	/// </summary>
	/// <param name="recents">The list of projects.</param>
	/// <param name="summaries">Reads a project file.</param>
	/// <param name="openFiles">The files of the open projects.</param>
	/// <param name="cancellationToken">A token that cancels the reading.</param>
	/// <returns>The projects, in the order of the list.</returns>
	public static async Task<IReadOnlyList<ListedProject>> ListAsync(this IRecentProjectsStore recents, IRecentProjectSummaryReader summaries, IReadOnlyList<string> openFiles, CancellationToken cancellationToken = default)
	{
		IReadOnlyList<RecentProject> entries = await recents.LoadAsync(cancellationToken).ConfigureAwait(true);

		// The summaries read a file each, which is no work for the UI thread.
		return await Task.Run(() => entries.Select(Describe).ToArray(), cancellationToken).ConfigureAwait(true);

		ListedProject Describe(RecentProject entry)
			=> new(entry, openFiles.Any(file => FolderPaths.IsSame(file, entry.ProjectFile)), entry.IsMissing() ? null : summaries.Read(entry.ProjectFile));
	}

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

/// <summary>
/// A project of the start page with what its file says.
/// </summary>
/// <param name="Entry">The entry of the list.</param>
/// <param name="IsOpen">Whether the project is open.</param>
/// <param name="Summary">The name and the engine, or <see langword="null"/> when the file is missing. A file that cannot be read gives its own name and no engine.</param>
public sealed record ListedProject(RecentProject Entry, bool IsOpen, RecentProjectSummary? Summary)
{
	/// <summary>Gets a value indicating whether the project file is not there now.</summary>
	public bool IsMissing => Summary is null;
}
