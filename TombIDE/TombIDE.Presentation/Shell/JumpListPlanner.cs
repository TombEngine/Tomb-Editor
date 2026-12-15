using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombIDE.Core.Recents;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// What the taskbar jump list of the IDE shows (plan step 4.1): the recent projects, by project name, newest first. The list is made here and given to the window system by the
/// WPF layer, so the choice of the entries is a plain function that a test can run.
/// </summary>
public static class JumpListPlanner
{
	/// <summary>The most entries that the list shows.</summary>
	public const int MaxEntries = 10;

	/// <summary>
	/// Chooses the entries of the jump list.
	/// </summary>
	/// <param name="recents">The list of projects, in the order of the list.</param>
	/// <param name="nameOf">Reads the name of a project from its project file; it returns <see langword="null"/> when it cannot (the file name is the name then).</param>
	/// <param name="exists">Tells whether a file is there; a project whose file is not there is left out, since a click on it could only fail.</param>
	/// <returns>The entries: the projects that were opened, the one opened last first, then the projects that were never opened in the order of the list; at most <see cref="MaxEntries"/>.</returns>
	public static IReadOnlyList<JumpListEntry> Plan(IReadOnlyList<RecentProject> recents, Func<string, string?> nameOf, Func<string, bool>? exists = null)
	{
		Func<string, bool> fileExists = exists ?? File.Exists;

		return
		[
			.. recents
				.Select((recent, position) => (Recent: recent, Position: position))
				.Where(item => fileExists(item.Recent.ProjectFile))
				.OrderByDescending(static item => item.Recent.LastOpenedUtc.HasValue)
				.ThenByDescending(static item => item.Recent.LastOpenedUtc)
				.ThenBy(static item => item.Position)
				.Take(MaxEntries)
				.Select(item => new JumpListEntry(nameOf(item.Recent.ProjectFile) is { Length: > 0 } name ? name : Path.GetFileNameWithoutExtension(item.Recent.ProjectFile), item.Recent.Folder, item.Recent.ProjectFile))
		];
	}
}

/// <summary>
/// An entry of the taskbar jump list.
/// </summary>
/// <param name="Title">The name of the project.</param>
/// <param name="Description">The project folder, as the tip of the entry.</param>
/// <param name="ProjectFile">The project file that a click opens.</param>
public sealed record JumpListEntry(string Title, string Description, string ProjectFile);
